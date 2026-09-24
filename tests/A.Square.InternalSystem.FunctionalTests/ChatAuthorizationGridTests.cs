using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>
/// Authorization grid against the real Host: every Chat operation x every kind of caller.
/// Expected statuses come from the documented rules (Phase 3 authorization matrix), not from
/// observed output; any mismatch is reported with its cell. Set CHAT_GRID_REPORT to a file path to
/// also write the full matrix as markdown.
/// </summary>
public sealed partial class ChatHostEndToEndTests
{
    private enum Caller { None, NoChatUse, NonMember, Removed, Member, Admin, Owner }

    private static readonly Caller[] AllCallers = Enum.GetValues<Caller>();

    private sealed record GridUsers(
        ChatUser Owner,
        ChatUser Admin,
        ChatUser Member,
        ChatUser Member2,
        ChatUser Removed,
        ChatUser NonMember,
        ChatUser NoChatUse,
        ChatUser Target);

    private sealed record Cell(
        Guid GroupId,
        Guid MessageId,
        Guid MessageVersion,
        long MessageSequence,
        Guid AttachedAttachmentId,
        Guid StagedAttachmentId,
        Guid MemberTarget);

    private static readonly string[] GroupOperations =
    [
        "list", "createDirect", "createGroup", "archive", "unarchive", "addMember", "removeMember",
        "changeRole", "transfer", "leave", "send", "listMessages", "edit", "delete", "read", "replay",
        "upload", "attach", "download",
    ];

    [Fact]
    public async Task Authorization_grid_every_operation_by_every_caller_returns_the_documented_status()
    {
        var ct = TestContext.Current.CancellationToken;
        var storageRoot = Path.Combine(Path.GetTempPath(), $"asq-chat-grid-{Guid.NewGuid():N}");
        try
        {
            await using var chatFactory = CreateChatFactory(storageRoot: storageRoot, developmentScanner: true, relaxedRateLimits: true);
            var users = await CreateGridUsersAsync(chatFactory, ct);
            using var http = chatFactory.CreateClient();
            var results = new List<(string Op, Caller Caller, string Variant, HttpStatusCode Expected, HttpStatusCode Actual)>();

            foreach (var op in GroupOperations)
            {
                foreach (var caller in AllCallers)
                {
                    var expected = Expected(op, caller);
                    var cell = await NewCellAsync(http, users, ct);
                    var actual = await RunAsync(http, users, op, caller, cell, ct);
                    results.Add((op, caller, "group", expected, actual));
                }
            }

            // Archive is a per-member view flag, not a lock: the same operations behave identically
            // once the caller has archived the conversation.
            foreach (var op in new[] { "send", "listMessages", "read", "replay", "upload", "attach", "download", "addMember", "removeMember" })
            {
                foreach (var caller in new[] { Caller.Member, Caller.Admin, Caller.Owner })
                {
                    var cell = await NewCellAsync(http, users, ct);
                    var archived = await CallAsync(http, UserFor(users, caller), HttpMethod.Put, $"conversations/{cell.GroupId}/archive", null, ct);
                    Assert.Equal(HttpStatusCode.NoContent, archived.Status);
                    results.Add((op, caller, "archived", Expected(op, caller), await RunAsync(http, users, op, caller, cell, ct)));
                }
            }

            // Direct conversations are immutable: membership operations never apply, and outsiders see 404.
            foreach (var op in new[] { "addMember", "removeMember", "changeRole", "transfer", "leave", "send", "listMessages", "replay", "archive" })
            {
                foreach (var caller in new[] { Caller.Member, Caller.NonMember })
                {
                    var direct = await CallAsync(http, users.Member, HttpMethod.Post, "direct-conversations",
                        new { otherParticipant = new { employeeId = users.Owner.Id } }, ct);
                    Assert.True(direct.Status is HttpStatusCode.Created or HttpStatusCode.OK, "direct setup failed");
                    var cell = new Cell(direct.Body.GetProperty("id").GetGuid(), Guid.Empty, Guid.Empty, 0, Guid.Empty, Guid.Empty, users.Owner.Id);
                    results.Add((op, caller, "direct", ExpectedDirect(op, caller), await RunAsync(http, users, op, caller, cell, ct)));
                }
            }

            WriteGridReport(results);
            var mismatches = results.Where(r => r.Expected != r.Actual)
                .Select(r => $"{r.Op} [{r.Variant}] as {r.Caller}: expected {(int)r.Expected} {r.Expected}, got {(int)r.Actual} {r.Actual}")
                .ToArray();
            Assert.True(mismatches.Length == 0, $"{mismatches.Length} of {results.Count} cells differ:{Environment.NewLine}{string.Join(Environment.NewLine, mismatches)}");
        }
        finally
        {
            if (Directory.Exists(storageRoot))
            {
                Directory.Delete(storageRoot, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Hub_authorization_grid_and_live_delivery_reach_only_current_members()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var chatFactory = CreateChatFactory(relaxedRateLimits: true);
        var users = await CreateGridUsersAsync(chatFactory, ct);
        using var http = chatFactory.CreateClient();

        // Connect: no token and no Chat.Use never reach the hub; every Chat.Use caller may connect
        // (membership matters for what is delivered, not for connecting).
        var anonymous = BuildHub(chatFactory, string.Empty, new ConcurrentQueue<JsonElement>());
        await Assert.ThrowsAnyAsync<Exception>(() => anonymous.StartAsync(ct));
        await anonymous.DisposeAsync();
        var forbidden = BuildHub(chatFactory, users.NoChatUse.Token, new ConcurrentQueue<JsonElement>());
        await Assert.ThrowsAnyAsync<Exception>(() => forbidden.StartAsync(ct));
        await forbidden.DisposeAsync();

        var cell = await NewCellAsync(http, users, ct, withAttachments: false);
        var received = new Dictionary<Caller, ConcurrentQueue<JsonElement>>();
        var hubs = new List<HubConnection>();
        try
        {
            foreach (var caller in new[] { Caller.NonMember, Caller.Removed, Caller.Member, Caller.Admin, Caller.Owner })
            {
                received[caller] = new ConcurrentQueue<JsonElement>();
                var hub = BuildHub(chatFactory, UserFor(users, caller)!.Token, received[caller]);
                await hub.StartAsync(ct);
                Assert.Equal(HubConnectionState.Connected, hub.State);
                hubs.Add(hub);
            }

            Assert.Equal(HttpStatusCode.Created, (await CallAsync(http, users.Owner, HttpMethod.Post, $"conversations/{cell.GroupId}/messages",
                new { clientMessageId = Guid.NewGuid(), body = "members only", attachmentIds = Array.Empty<Guid>() }, ct)).Status);
            foreach (var caller in new[] { Caller.Member, Caller.Admin, Caller.Owner })
            {
                await WaitForEventAsync(received[caller], "message.created", ct);
            }

            await Task.Delay(1500, ct);
            foreach (var caller in new[] { Caller.NonMember, Caller.Removed })
            {
                Assert.DoesNotContain(received[caller], e =>
                    e.TryGetProperty("conversationId", out var id) && id.GetGuid() == cell.GroupId);
            }
        }
        finally
        {
            foreach (var hub in hubs)
            {
                await hub.DisposeAsync();
            }
        }
    }

    private static HttpStatusCode Expected(string op, Caller caller)
    {
        if (caller == Caller.None) return HttpStatusCode.Unauthorized;
        if (caller == Caller.NoChatUse) return HttpStatusCode.Forbidden;
        var outsider = caller is Caller.NonMember or Caller.Removed;
        var owner = caller == Caller.Owner;
        var manager = caller is Caller.Owner or Caller.Admin;
        return op switch
        {
            "list" => HttpStatusCode.OK,
            "createDirect" or "createGroup" => HttpStatusCode.Created,
            "archive" or "unarchive" => outsider ? HttpStatusCode.NotFound : HttpStatusCode.NoContent,
            "addMember" or "removeMember" => outsider ? HttpStatusCode.NotFound : manager ? HttpStatusCode.NoContent : HttpStatusCode.Conflict,
            "changeRole" => outsider ? HttpStatusCode.NotFound : owner ? HttpStatusCode.NoContent : HttpStatusCode.Conflict,
            "transfer" => owner ? HttpStatusCode.NoContent : HttpStatusCode.NotFound,
            "leave" => outsider ? HttpStatusCode.NotFound : owner ? HttpStatusCode.Conflict : HttpStatusCode.NoContent,
            "send" or "upload" => outsider ? HttpStatusCode.NotFound : HttpStatusCode.Created,
            "listMessages" or "replay" => outsider ? HttpStatusCode.NotFound : HttpStatusCode.OK,
            // Only the original sender (the Member) may edit or delete; managers may not.
            "edit" => outsider ? HttpStatusCode.NotFound : caller == Caller.Member ? HttpStatusCode.OK : HttpStatusCode.Conflict,
            "delete" => outsider ? HttpStatusCode.NotFound : caller == Caller.Member ? HttpStatusCode.NoContent : HttpStatusCode.Conflict,
            "read" => outsider ? HttpStatusCode.NotFound : HttpStatusCode.NoContent,
            // Attachments are resolved before membership, and only the uploader (the Member) may use a
            // staged one, so everyone else gets 503 instead of resource detail.
            "attach" => caller == Caller.Member ? HttpStatusCode.Created : HttpStatusCode.ServiceUnavailable,
            "download" => outsider ? HttpStatusCode.NotFound : HttpStatusCode.OK,
            _ => throw new ArgumentOutOfRangeException(nameof(op), op, null),
        };
    }

    private static HttpStatusCode ExpectedDirect(string op, Caller caller)
    {
        if (caller == Caller.NonMember) return HttpStatusCode.NotFound;
        return op switch
        {
            "addMember" or "removeMember" => HttpStatusCode.Conflict,
            "changeRole" => HttpStatusCode.Conflict,
            "transfer" => HttpStatusCode.NotFound,
            "leave" => HttpStatusCode.Conflict,
            "send" => HttpStatusCode.Created,
            "listMessages" or "replay" => HttpStatusCode.OK,
            "archive" => HttpStatusCode.NoContent,
            _ => throw new ArgumentOutOfRangeException(nameof(op), op, null),
        };
    }

    private static ChatUser? UserFor(GridUsers users, Caller caller) => caller switch
    {
        Caller.None => null,
        Caller.NoChatUse => users.NoChatUse,
        Caller.NonMember => users.NonMember,
        Caller.Removed => users.Removed,
        Caller.Member => users.Member,
        Caller.Admin => users.Admin,
        Caller.Owner => users.Owner,
        _ => throw new ArgumentOutOfRangeException(nameof(caller), caller, null),
    };

    private async Task<GridUsers> CreateGridUsersAsync(WebApplicationFactory<Program> chatFactory, CancellationToken ct)
    {
        var u = await CreateUsersAsync(
            chatFactory,
            [("Owner", true), ("Admin", true), ("Member", true), ("Member2", true), ("Removed", true), ("NonMember", true), ("NoChatUse", false), ("Target", true)],
            ct);
        return new GridUsers(u[0], u[1], u[2], u[3], u[4], u[5], u[6], u[7]);
    }

    /// <summary>
    /// A fresh group per cell: Owner, Admin, Member and Member2 are active, Removed was added then
    /// removed, NonMember never joined. Member has sent a message, has one attached attachment and one
    /// staged (unattached) attachment.
    /// </summary>
    private async Task<Cell> NewCellAsync(HttpClient http, GridUsers users, CancellationToken ct, bool withAttachments = true)
    {
        var group = await CallAsync(http, users.Owner, HttpMethod.Post, "group-conversations",
            new
            {
                title = "grid",
                initialMembers = new[]
                {
                    new { employeeId = users.Admin.Id }, new { employeeId = users.Member.Id },
                    new { employeeId = users.Member2.Id }, new { employeeId = users.Removed.Id },
                },
            }, ct);
        Assert.Equal(HttpStatusCode.Created, group.Status);
        var groupId = group.Body.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await CallAsync(http, users.Owner, HttpMethod.Put,
            $"conversations/{groupId}/members/{users.Admin.Id}/role", new { role = 2 }, ct)).Status);
        Assert.Equal(HttpStatusCode.NoContent, (await CallAsync(http, users.Owner, HttpMethod.Delete,
            $"conversations/{groupId}/members/{users.Removed.Id}", null, ct)).Status);

        var seed = await CallAsync(http, users.Member, HttpMethod.Post, $"conversations/{groupId}/messages",
            new { clientMessageId = Guid.NewGuid(), body = "seed", attachmentIds = Array.Empty<Guid>() }, ct);
        Assert.Equal(HttpStatusCode.Created, seed.Status);

        var attachedId = Guid.Empty;
        var stagedId = Guid.Empty;
        if (withAttachments)
        {
            var attached = await UploadAsync(http, users.Member, groupId, "attached.txt", "text/plain", "attached"u8.ToArray(), ct);
            Assert.Equal(HttpStatusCode.Created, attached.Status);
            attachedId = attached.Body.GetProperty("attachmentId").GetGuid();
            Assert.Equal(HttpStatusCode.Created, (await CallAsync(http, users.Member, HttpMethod.Post, $"conversations/{groupId}/messages",
                new { clientMessageId = Guid.NewGuid(), body = "with file", attachmentIds = new[] { attachedId } }, ct)).Status);

            var staged = await UploadAsync(http, users.Member, groupId, "staged.txt", "text/plain", "staged"u8.ToArray(), ct);
            Assert.Equal(HttpStatusCode.Created, staged.Status);
            stagedId = staged.Body.GetProperty("attachmentId").GetGuid();
        }

        return new Cell(
            groupId,
            seed.Body.GetProperty("id").GetGuid(),
            seed.Body.GetProperty("rowVersion").GetGuid(),
            seed.Body.GetProperty("sequence").GetInt64(),
            attachedId,
            stagedId,
            users.Member2.Id);
    }

    private static async Task<HttpStatusCode> RunAsync(
        HttpClient http,
        GridUsers users,
        string op,
        Caller caller,
        Cell cell,
        CancellationToken ct)
    {
        var actor = UserFor(users, caller);
        var g = cell.GroupId;
        if (op == "upload")
        {
            return (await UploadAsync(http, actor, g, "u.txt", "text/plain", "upload"u8.ToArray(), ct)).Status;
        }

        if (op == "download")
        {
            return (await DownloadAsync(http, actor, g, cell.AttachedAttachmentId, ct)).Status;
        }

        var call = op switch
        {
            "list" => (HttpMethod.Get, "conversations", (object?)null),
            "createDirect" => (HttpMethod.Post, "direct-conversations", new { otherParticipant = new { employeeId = users.Target.Id } }),
            "createGroup" => (HttpMethod.Post, "group-conversations", new { title = "made", initialMembers = new[] { new { employeeId = users.Target.Id } } }),
            "archive" => (HttpMethod.Put, $"conversations/{g}/archive", null),
            "unarchive" => (HttpMethod.Put, $"conversations/{g}/unarchive", null),
            "addMember" => (HttpMethod.Post, $"conversations/{g}/members", new { member = new { employeeId = users.Target.Id } }),
            "removeMember" => (HttpMethod.Delete, $"conversations/{g}/members/{cell.MemberTarget}", null),
            "changeRole" => (HttpMethod.Put, $"conversations/{g}/members/{cell.MemberTarget}/role", new { role = 2 }),
            "transfer" => (HttpMethod.Post, $"conversations/{g}/ownership", new { newOwner = new { employeeId = users.Admin.Id } }),
            "leave" => (HttpMethod.Post, $"conversations/{g}/leave", null),
            "send" => (HttpMethod.Post, $"conversations/{g}/messages", new { clientMessageId = Guid.NewGuid(), body = "hi", attachmentIds = Array.Empty<Guid>() }),
            "listMessages" => (HttpMethod.Get, $"conversations/{g}/messages", null),
            "edit" => (HttpMethod.Put, $"conversations/{g}/messages/{cell.MessageId}", new { body = "edited", expectedVersion = cell.MessageVersion }),
            "delete" => (HttpMethod.Delete, $"conversations/{g}/messages/{cell.MessageId}?expectedVersion={cell.MessageVersion}", null),
            "read" => (HttpMethod.Put, $"conversations/{g}/read", new { sequence = Math.Max(1, cell.MessageSequence) }),
            "replay" => (HttpMethod.Get, $"conversations/{g}/events?afterPosition=0&limit=10", null),
            "attach" => (HttpMethod.Post, $"conversations/{g}/messages", new { clientMessageId = Guid.NewGuid(), body = (string?)null, attachmentIds = new[] { cell.StagedAttachmentId } }),
            _ => throw new ArgumentOutOfRangeException(nameof(op), op, null),
        };
        return (await CallAsync(http, actor, call.Item1, call.Item2, call.Item3, ct)).Status;
    }

    private static void WriteGridReport(
        IReadOnlyList<(string Op, Caller Caller, string Variant, HttpStatusCode Expected, HttpStatusCode Actual)> results)
    {
        var path = Environment.GetEnvironmentVariable("CHAT_GRID_REPORT");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var report = new StringBuilder();
        report.AppendLine("| Operation | Variant | Caller | Expected | Actual | Result |");
        report.AppendLine("|---|---|---|---|---|---|");
        foreach (var r in results)
        {
            report.AppendLine($"| {r.Op} | {r.Variant} | {r.Caller} | {(int)r.Expected} | {(int)r.Actual} | {(r.Expected == r.Actual ? "PASS" : "FAIL")} |");
        }

        File.WriteAllText(path, report.ToString());
    }
}
