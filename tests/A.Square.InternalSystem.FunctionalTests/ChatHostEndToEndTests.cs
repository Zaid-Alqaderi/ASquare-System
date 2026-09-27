using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.PostgreSqlIntegrationTests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrgEmployee = A.Square.InternalSystem.Organization.Domain.Employee;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>
/// Drives the real Host (real Identity token issuing and validation, real PostgreSQL, real
/// SignalR) with Chat enabled: Human JWT → Chat.Use → actor resolution → HTTP and hub.
/// </summary>
[Collection(HostCollection.Name)]
public sealed partial class ChatHostEndToEndTests(InternalSystemWebApplicationFactory factory)
{
    private sealed record ChatUser(Guid Id, string Token);

    [Fact]
    public async Task Login_token_to_direct_conversation_live_delivery_read_cursor_leave_and_archive_flow()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var chatFactory = CreateChatFactory();
        var (alice, bob, carol, outsider, _) = await PrepareUsersAsync(chatFactory, ct);
        using var http = chatFactory.CreateClient();

        // Authentication chain: no token, and a token without Chat.Use, never reach Chat.
        Assert.Equal(HttpStatusCode.Unauthorized, (await CallAsync(http, null, HttpMethod.Get, "conversations", null, ct)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await CallAsync(http, outsider, HttpMethod.Get, "conversations", null, ct)).Status);

        // Bob connects to the hub; only the per-user group is joined.
        var bobEvents = new ConcurrentQueue<JsonElement>();
        await using var bobHub = BuildHub(chatFactory, bob.Token, bobEvents);
        await bobHub.StartAsync(ct);

        // Alice opens a direct conversation with Bob and sends a message.
        var created = await CallAsync(http, alice, HttpMethod.Post, "direct-conversations",
            new { otherParticipant = new { employeeId = bob.Id } }, ct);
        Assert.Equal(HttpStatusCode.Created, created.Status);
        var directId = created.Body.GetProperty("id").GetGuid();

        var sent = await CallAsync(http, alice, HttpMethod.Post, $"conversations/{directId}/messages",
            new { clientMessageId = Guid.NewGuid(), body = "hello bob", attachmentIds = Array.Empty<Guid>() }, ct);
        Assert.Equal(HttpStatusCode.Created, sent.Status);
        var sequence = sent.Body.GetProperty("sequence").GetInt64();

        // Persisted message + event, and live delivery to Bob.
        var live = await WaitForEventAsync(bobEvents, "message.created", ct);
        Assert.Equal(directId, live.GetProperty("conversationId").GetGuid());
        var messages = await CallAsync(http, bob, HttpMethod.Get, $"conversations/{directId}/messages", null, ct);
        Assert.Equal("hello bob", Assert.Single(messages.Body.EnumerateArray()).GetProperty("body").GetString());
        var replay = await CallAsync(http, bob, HttpMethod.Get, $"conversations/{directId}/events?afterPosition=0&limit=100", null, ct);
        Assert.Contains(replay.Body.GetProperty("events").EnumerateArray(),
            e => e.GetProperty("eventType").GetString() == "message.created");

        // Read cursor is persisted.
        Assert.Equal(HttpStatusCode.NoContent, (await CallAsync(http, bob, HttpMethod.Put, $"conversations/{directId}/read", new { sequence }, ct)).Status);
        var bobList = await CallAsync(http, bob, HttpMethod.Get, "conversations", null, ct);
        var bobDirect = Assert.Single(bobList.Body.EnumerateArray(), c => c.GetProperty("id").GetGuid() == directId);
        Assert.Equal(sequence, bobDirect.GetProperty("lastReadSequence").GetInt64());
        Assert.Equal(0, bobDirect.GetProperty("unreadCount").GetInt64());

        // Per-member archive: Bob archives, Alice is unaffected, a new message unarchives Bob.
        Assert.Equal(HttpStatusCode.NoContent, (await CallAsync(http, bob, HttpMethod.Put, $"conversations/{directId}/archive", null, ct)).Status);
        Assert.Empty((await CallAsync(http, bob, HttpMethod.Get, "conversations", null, ct)).Body.EnumerateArray());
        Assert.Contains((await CallAsync(http, alice, HttpMethod.Get, "conversations", null, ct)).Body.EnumerateArray(),
            c => c.GetProperty("id").GetGuid() == directId);
        Assert.Equal(HttpStatusCode.Created, (await CallAsync(http, alice, HttpMethod.Post, $"conversations/{directId}/messages",
            new { clientMessageId = Guid.NewGuid(), body = "still there?", attachmentIds = Array.Empty<Guid>() }, ct)).Status);
        Assert.Contains((await CallAsync(http, bob, HttpMethod.Get, "conversations", null, ct)).Body.EnumerateArray(),
            c => c.GetProperty("id").GetGuid() == directId && !c.GetProperty("isArchived").GetBoolean());

        // Reopening the direct conversation reuses it.
        var reopened = await CallAsync(http, alice, HttpMethod.Post, "direct-conversations",
            new { otherParticipant = new { employeeId = bob.Id } }, ct);
        Assert.Equal(directId, reopened.Body.GetProperty("id").GetGuid());

        // Group: minimum size, leave, loses access, no future delivery.
        var carolEvents = new ConcurrentQueue<JsonElement>();
        await using var carolHub = BuildHub(chatFactory, carol.Token, carolEvents);
        await carolHub.StartAsync(ct);
        var solo = await CallAsync(http, alice, HttpMethod.Post, "group-conversations",
            new { title = "Solo", initialMembers = Array.Empty<object>() }, ct);
        Assert.Equal(HttpStatusCode.BadRequest, solo.Status);
        Assert.Equal("ASQ-CHAT-GROUP-MINIMUM-MEMBERS", solo.Body.GetProperty("title").GetString());

        var group = await CallAsync(http, alice, HttpMethod.Post, "group-conversations",
            new { title = "Team", initialMembers = new[] { new { employeeId = bob.Id }, new { employeeId = carol.Id } } }, ct);
        Assert.Equal(HttpStatusCode.Created, group.Status);
        var groupId = group.Body.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NoContent, (await CallAsync(http, carol, HttpMethod.Post, $"conversations/{groupId}/leave", null, ct)).Status);
        // The leaver is notified once (alsoIncludeEmployeeId): one event for being added, one for leaving.
        await WaitForCountAsync(carolEvents, "conversation.membershipChanged", 2, ct);
        Assert.DoesNotContain((await CallAsync(http, carol, HttpMethod.Get, "conversations", null, ct)).Body.EnumerateArray(),
            c => c.GetProperty("id").GetGuid() == groupId);
        var afterLeave = await CallAsync(http, carol, HttpMethod.Post, $"conversations/{groupId}/messages",
            new { clientMessageId = Guid.NewGuid(), body = "am I in?", attachmentIds = Array.Empty<Guid>() }, ct);
        Assert.Equal(HttpStatusCode.NotFound, afterLeave.Status);

        var belowMinimum = await CallAsync(http, alice, HttpMethod.Delete, $"conversations/{groupId}/members/{bob.Id}", null, ct);
        Assert.Equal(HttpStatusCode.Conflict, belowMinimum.Status);
        Assert.Equal("ASQ-CHAT-GROUP-MINIMUM-MEMBERS", belowMinimum.Body.GetProperty("title").GetString());

        carolEvents.Clear();
        Assert.Equal(HttpStatusCode.Created, (await CallAsync(http, alice, HttpMethod.Post, $"conversations/{groupId}/messages",
            new { clientMessageId = Guid.NewGuid(), body = "after carol left", attachmentIds = Array.Empty<Guid>() }, ct)).Status);
        await WaitForEventAsync(bobEvents, "message.created", ct);
        await Task.Delay(500, ct);
        Assert.DoesNotContain(carolEvents, e => e.GetProperty("eventType").GetString() == "message.created");
    }

    [Fact]
    public async Task Reactions_are_one_per_person_replaceable_removable_live_and_only_for_members()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var chatFactory = CreateChatFactory();
        var (alice, bob, carol, _, dave) = await PrepareUsersAsync(chatFactory, ct);
        using var http = chatFactory.CreateClient();
        var aliceEvents = new ConcurrentQueue<JsonElement>();
        var daveEvents = new ConcurrentQueue<JsonElement>();
        await using var aliceHub = BuildHub(chatFactory, alice.Token, aliceEvents);
        await using var daveHub = BuildHub(chatFactory, dave.Token, daveEvents);
        await aliceHub.StartAsync(ct);
        await daveHub.StartAsync(ct);

        var group = await CallAsync(http, alice, HttpMethod.Post, "group-conversations",
            new { title = "Reactions", initialMembers = new[] { new { employeeId = bob.Id }, new { employeeId = carol.Id } } }, ct);
        var groupId = group.Body.GetProperty("id").GetGuid();
        var sent = await CallAsync(http, alice, HttpMethod.Post, $"conversations/{groupId}/messages",
            new { clientMessageId = Guid.NewGuid(), body = "react to me", attachmentIds = Array.Empty<Guid>() }, ct);
        var messageId = sent.Body.GetProperty("id").GetGuid();
        var path = $"conversations/{groupId}/messages/{messageId}/reaction";

        // Bob likes it: the summary comes back, and Alice (another member) is told live; Dave (not a member) is not.
        var like = await CallAsync(http, bob, HttpMethod.Put, path, new { reaction = "like" }, ct);
        Assert.Equal(HttpStatusCode.OK, like.Status);
        var summary = Assert.Single(like.Body.EnumerateArray());
        Assert.Equal("like", summary.GetProperty("reaction").GetString());
        Assert.Equal(1, summary.GetProperty("count").GetInt32());
        var live = await WaitForEventAsync(aliceEvents, "chatReaction", ct);
        Assert.Equal(messageId, live.GetProperty("payload").GetProperty("messageId").GetGuid());
        Assert.Equal("like", Assert.Single(live.GetProperty("payload").GetProperty("reactions").EnumerateArray()).GetProperty("reaction").GetString());

        // Reacting again replaces (one per person); carol adds a different one; counts are per type.
        Assert.Equal("love", Assert.Single((await CallAsync(http, bob, HttpMethod.Put, path, new { reaction = "love" }, ct)).Body.EnumerateArray()).GetProperty("reaction").GetString());
        var both = await CallAsync(http, carol, HttpMethod.Put, path, new { reaction = "haha" }, ct);
        Assert.Equal(2, both.Body.GetArrayLength());

        // History carries the reactions with who reacted.
        var history = await CallAsync(http, alice, HttpMethod.Get, $"conversations/{groupId}/messages", null, ct);
        var reactions = Assert.Single(history.Body.EnumerateArray()).GetProperty("reactions");
        Assert.Contains(reactions.EnumerateArray(), r => r.GetProperty("reaction").GetString() == "love"
            && r.GetProperty("employeeIds").EnumerateArray().Any(id => id.GetGuid() == bob.Id));

        // Removing clears only mine, and is idempotent.
        var removed = await CallAsync(http, bob, HttpMethod.Delete, path, null, ct);
        Assert.True(removed.Status == HttpStatusCode.OK, $"DELETE reaction -> {removed.Status} {removed.Body}");
        Assert.Equal("haha", Assert.Single(removed.Body.EnumerateArray()).GetProperty("reaction").GetString());
        Assert.Equal(HttpStatusCode.OK, (await CallAsync(http, bob, HttpMethod.Delete, path, null, ct)).Status);

        // Rules: unknown reaction 400, non-member 404 (and no push), deleted message 409.
        var invalid = await CallAsync(http, bob, HttpMethod.Put, path, new { reaction = "poop" }, ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.Status);
        Assert.Equal("ASQ-CHAT-INVALID-REACTION", invalid.Body.GetProperty("title").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await CallAsync(http, dave, HttpMethod.Put, path, new { reaction = "like" }, ct)).Status);
        await Task.Delay(400, ct);
        Assert.DoesNotContain(daveEvents, e => e.GetProperty("eventType").GetString() == "chatReaction");
        Assert.Equal(HttpStatusCode.NoContent, (await CallAsync(http, alice, HttpMethod.Delete,
            $"conversations/{groupId}/messages/{messageId}?expectedVersion={sent.Body.GetProperty("rowVersion").GetGuid()}", null, ct)).Status);
        var afterDelete = await CallAsync(http, bob, HttpMethod.Put, path, new { reaction = "like" }, ct);
        Assert.Equal(HttpStatusCode.Conflict, afterDelete.Status);
        Assert.Equal("ASQ-CHAT-MESSAGE-DELETED", afterDelete.Body.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Own_messages_are_never_unread_for_the_sender_but_are_for_everyone_else()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var chatFactory = CreateChatFactory();
        var (alice, bob, _, _, _) = await PrepareUsersAsync(chatFactory, ct);
        using var http = chatFactory.CreateClient();

        var direct = await CallAsync(http, alice, HttpMethod.Post, "direct-conversations",
            new { otherParticipant = new { employeeId = bob.Id } }, ct);
        var conversationId = direct.Body.GetProperty("id").GetGuid();
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Created, (await CallAsync(http, alice, HttpMethod.Post, $"conversations/{conversationId}/messages",
                new { clientMessageId = Guid.NewGuid(), body = $"m{i}", attachmentIds = Array.Empty<Guid>() }, ct)).Status);
        }

        async Task<long> UnreadAsync(ChatUser user) =>
            (await CallAsync(http, user, HttpMethod.Get, "conversations", null, ct)).Body.EnumerateArray()
                .Single(c => c.GetProperty("id").GetGuid() == conversationId).GetProperty("unreadCount").GetInt64();
        Assert.Equal(0, await UnreadAsync(alice));
        Assert.Equal(3, await UnreadAsync(bob));
    }

    [Fact]
    public async Task Typing_is_ephemeral_reaches_only_other_active_members_and_read_positions_are_visible()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var chatFactory = CreateChatFactory();
        var (alice, bob, carol, _, dave) = await PrepareUsersAsync(chatFactory, ct);
        using var http = chatFactory.CreateClient();

        var aliceEvents = new ConcurrentQueue<JsonElement>();
        var bobEvents = new ConcurrentQueue<JsonElement>();
        var daveEvents = new ConcurrentQueue<JsonElement>();
        await using var aliceHub = BuildHub(chatFactory, alice.Token, aliceEvents);
        await using var bobHub = BuildHub(chatFactory, bob.Token, bobEvents);
        await using var daveHub = BuildHub(chatFactory, dave.Token, daveEvents);
        await aliceHub.StartAsync(ct);
        await bobHub.StartAsync(ct);
        await daveHub.StartAsync(ct);

        var group = await CallAsync(http, alice, HttpMethod.Post, "group-conversations",
            new { title = "Typing", initialMembers = new[] { new { employeeId = bob.Id }, new { employeeId = carol.Id } } }, ct);
        var groupId = group.Body.GetProperty("id").GetGuid();
        static int TypingCount(ConcurrentQueue<JsonElement> q) =>
            q.Count(e => e.GetProperty("eventType").GetString() == "chatTyping");

        // Bob types: Alice is told; Bob is not told about himself; Dave (not a member) hears nothing.
        await bobHub.InvokeAsync("SetTyping", groupId, true, ct);
        var typing = await WaitForEventAsync(aliceEvents, "chatTyping", ct);
        var payload = typing.GetProperty("payload");
        Assert.Equal(groupId, payload.GetProperty("conversationId").GetGuid());
        Assert.Equal(bob.Id, payload.GetProperty("employeeId").GetGuid());
        Assert.True(payload.GetProperty("isTyping").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(payload.GetProperty("displayName").GetString()));

        // A non-member calling SetTyping is ignored silently: no error, nothing delivered to the members.
        await daveHub.InvokeAsync("SetTyping", groupId, true, ct);
        // A burst from Bob is throttled to one "typing" push; "stopped" always goes through.
        await bobHub.InvokeAsync("SetTyping", groupId, true, ct);
        await bobHub.InvokeAsync("SetTyping", groupId, true, ct);
        await bobHub.InvokeAsync("SetTyping", groupId, false, ct);
        await Task.Delay(700, ct);
        Assert.Equal(2, TypingCount(aliceEvents));
        Assert.Equal(0, TypingCount(bobEvents));
        Assert.Equal(0, TypingCount(daveEvents));
        var stopped = aliceEvents.Last(e => e.GetProperty("eventType").GetString() == "chatTyping");
        Assert.False(stopped.GetProperty("payload").GetProperty("isTyping").GetBoolean());

        // Typing is never stored or replayed.
        var replay = await CallAsync(http, alice, HttpMethod.Get, $"conversations/{groupId}/events?afterPosition=0&limit=100", null, ct);
        Assert.DoesNotContain(replay.Body.GetProperty("events").EnumerateArray(),
            e => e.GetProperty("eventType").GetString()!.Contains("typing", StringComparison.OrdinalIgnoreCase));

        // Read positions: each participant carries their own read cursor.
        var sent = await CallAsync(http, alice, HttpMethod.Post, $"conversations/{groupId}/messages",
            new { clientMessageId = Guid.NewGuid(), body = "seen?", attachmentIds = Array.Empty<Guid>() }, ct);
        var sequence = sent.Body.GetProperty("sequence").GetInt64();
        Assert.Equal(HttpStatusCode.NoContent, (await CallAsync(http, bob, HttpMethod.Put, $"conversations/{groupId}/read", new { sequence }, ct)).Status);
        var aliceList = await CallAsync(http, alice, HttpMethod.Get, "conversations", null, ct);
        var conversation = Assert.Single(aliceList.Body.EnumerateArray(), c => c.GetProperty("id").GetGuid() == groupId);
        long ReadOf(Guid employeeId) => conversation.GetProperty("participants").EnumerateArray()
            .Single(p => p.GetProperty("employeeId").GetGuid() == employeeId).GetProperty("lastReadSequence").GetInt64();
        Assert.Equal(sequence, ReadOf(bob.Id));
        Assert.Equal(0, ReadOf(carol.Id));
    }

    [Theory]
    [InlineData(HttpTransportType.WebSockets)]
    [InlineData(HttpTransportType.ServerSentEvents)]
    [InlineData(HttpTransportType.LongPolling)]
    public async Task Hub_connects_delivers_live_events_and_supports_replay_on_every_transport(HttpTransportType transport)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var chatFactory = CreateChatFactory();
        var (alice, bob, _, _, _) = await PrepareUsersAsync(chatFactory, ct);
        using var http = chatFactory.CreateClient();

        var bobEvents = new ConcurrentQueue<JsonElement>();
        await using var bobHub = BuildHub(chatFactory, bob.Token, bobEvents, transport);
        await bobHub.StartAsync(ct);
        Assert.Equal(HubConnectionState.Connected, bobHub.State);

        var direct = await CallAsync(http, alice, HttpMethod.Post, "direct-conversations",
            new { otherParticipant = new { employeeId = bob.Id } }, ct);
        var directId = direct.Body.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Created, (await CallAsync(http, alice, HttpMethod.Post, $"conversations/{directId}/messages",
            new { clientMessageId = Guid.NewGuid(), body = $"over {transport}", attachmentIds = Array.Empty<Guid>() }, ct)).Status);

        var live = await WaitForEventAsync(bobEvents, "message.created", ct);
        Assert.Equal(directId, live.GetProperty("conversationId").GetGuid());
        var replay = await CallAsync(http, bob, HttpMethod.Get, $"conversations/{directId}/events?afterPosition=0&limit=100", null, ct);
        Assert.Contains(replay.Body.GetProperty("events").EnumerateArray(),
            e => e.GetProperty("eventType").GetString() == "message.created");
    }

    private const string EicarText = "X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*";

    [Fact]
    public async Task Attachments_are_scanned_inline_delivered_live_and_downloadable_only_by_current_members()
    {
        var ct = TestContext.Current.CancellationToken;
        var storageRoot = Path.Combine(Path.GetTempPath(), $"asq-chat-e2e-{Guid.NewGuid():N}");
        var clamd = new FakeClamdServer();
        try
        {
            await using var chatFactory = CreateChatFactory(clamd.Port, storageRoot);
            var (alice, bob, carol, _, dave) = await PrepareUsersAsync(chatFactory, ct);
            using var http = chatFactory.CreateClient();
            var bobEvents = new ConcurrentQueue<JsonElement>();
            await using var bobHub = BuildHub(chatFactory, bob.Token, bobEvents);
            await bobHub.StartAsync(ct);

            var group = await CallAsync(http, alice, HttpMethod.Post, "group-conversations",
                new { title = "Files", initialMembers = new[] { new { employeeId = bob.Id }, new { employeeId = carol.Id } } }, ct);
            var groupId = group.Body.GetProperty("id").GetGuid();

            // Clean upload: scanned inline, returned Clean, bytes stored through the shared storage root.
            var payload = "attachment body"u8.ToArray();
            var upload = await UploadAsync(http, alice, groupId, "hello.txt", "text/plain", payload, ct);
            Assert.Equal(HttpStatusCode.Created, upload.Status);
            Assert.Equal("Clean", upload.Body.GetProperty("scanState").GetString());
            var attachmentId = upload.Body.GetProperty("attachmentId").GetGuid();
            Assert.Single(clamd.ReceivedStreams);
            Assert.NotEmpty(Directory.GetFiles(storageRoot, "*", SearchOption.AllDirectories));

            // EICAR is rejected, the upload fails and the bytes are removed.
            var filesBefore = Directory.GetFiles(storageRoot, "*", SearchOption.AllDirectories).Length;
            var infected = await UploadAsync(http, alice, groupId, "eicar.txt", "text/plain", System.Text.Encoding.ASCII.GetBytes(EicarText), ct);
            Assert.Equal(HttpStatusCode.BadRequest, infected.Status);
            Assert.Equal("ASQ-CHAT-ATTACHMENT-REJECTED", infected.Body.GetProperty("title").GetString());
            Assert.Equal(filesBefore, Directory.GetFiles(storageRoot, "*", SearchOption.AllDirectories).Length);

            // A staged (unattached) upload is not downloadable by anyone.
            Assert.Equal(HttpStatusCode.NotFound, (await DownloadAsync(http, alice, groupId, attachmentId, ct)).Status);

            // Attach to a message: live delivery carries the attachment id.
            var sent = await CallAsync(http, alice, HttpMethod.Post, $"conversations/{groupId}/messages",
                new { clientMessageId = Guid.NewGuid(), body = "see attached", attachmentIds = new[] { attachmentId } }, ct);
            Assert.Equal(HttpStatusCode.Created, sent.Status);
            var live = await WaitForEventAsync(bobEvents, "message.created", ct);
            Assert.Contains(live.GetProperty("message").GetProperty("attachmentIds").EnumerateArray(),
                id => id.GetGuid() == attachmentId);

            // Recipients get name, type and size with the message (live and from history), so no download is needed
            // just to render a chip; every attachment on a message is Clean.
            var liveAttachment = Assert.Single(live.GetProperty("message").GetProperty("attachments").EnumerateArray());
            Assert.Equal(attachmentId, liveAttachment.GetProperty("attachmentId").GetGuid());
            Assert.Equal("hello.txt", liveAttachment.GetProperty("originalName").GetString());
            Assert.Equal("text/plain", liveAttachment.GetProperty("contentType").GetString());
            Assert.Equal(payload.Length, liveAttachment.GetProperty("sizeBytes").GetInt64());
            var history = await CallAsync(http, bob, HttpMethod.Get, $"conversations/{groupId}/messages", null, ct);
            var historyAttachment = Assert.Single(
                Assert.Single(history.Body.EnumerateArray()).GetProperty("attachments").EnumerateArray());
            Assert.Equal("hello.txt", historyAttachment.GetProperty("originalName").GetString());

            // Members download with hardened headers; non-members are denied.
            var bobDownload = await DownloadAsync(http, bob, groupId, attachmentId, ct);
            Assert.Equal(HttpStatusCode.OK, bobDownload.Status);
            Assert.Equal(payload, bobDownload.Content);
            Assert.Contains("attachment", bobDownload.ContentDisposition, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(HttpStatusCode.NotFound, (await DownloadAsync(http, dave, groupId, attachmentId, ct)).Status);
            Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(http, dave, groupId, "x.txt", "text/plain", payload, ct)).Status);

            // A removed member loses download access.
            Assert.Equal(HttpStatusCode.OK, (await DownloadAsync(http, carol, groupId, attachmentId, ct)).Status);
            Assert.Equal(HttpStatusCode.NoContent, (await CallAsync(http, alice, HttpMethod.Delete, $"conversations/{groupId}/members/{carol.Id}", null, ct)).Status);
            Assert.Equal(HttpStatusCode.NotFound, (await DownloadAsync(http, carol, groupId, attachmentId, ct)).Status);

            // Scanner down: the upload fails closed and nothing new is stored or marked clean.
            var filesBeforeOutage = Directory.GetFiles(storageRoot, "*", SearchOption.AllDirectories).Length;
            await clamd.DisposeAsync();
            var outage = await UploadAsync(http, alice, groupId, "later.txt", "text/plain", payload, ct);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, outage.Status);
            Assert.Equal("ASQ-CHAT-ATTACHMENT-SCAN-UNAVAILABLE", outage.Body.GetProperty("title").GetString());
            Assert.Equal(filesBeforeOutage, Directory.GetFiles(storageRoot, "*", SearchOption.AllDirectories).Length);
        }
        finally
        {
            await clamd.DisposeAsync();
            if (Directory.Exists(storageRoot))
            {
                Directory.Delete(storageRoot, recursive: true);
            }
        }
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> UploadAsync(
        HttpClient http,
        ChatUser? user,
        Guid conversationId,
        string fileName,
        string contentType,
        byte[] content,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/internal/v1/chat/conversations/{conversationId}/attachments");
        if (user is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", user.Token);
        }

        request.Headers.Add("X-ASQ-File-Name", fileName);
        request.Content = new ByteArrayContent(content);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using var response = await http.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "null" : text);
        return (response.StatusCode, document.RootElement.Clone());
    }

    private static async Task<(HttpStatusCode Status, byte[] Content, string ContentDisposition)> DownloadAsync(
        HttpClient http,
        ChatUser? user,
        Guid conversationId,
        Guid attachmentId,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/internal/v1/chat/conversations/{conversationId}/attachments/{attachmentId}");
        if (user is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", user.Token);
        }

        using var response = await http.SendAsync(request, ct);
        return (
            response.StatusCode,
            await response.Content.ReadAsByteArrayAsync(ct),
            response.Content.Headers.ContentDisposition?.ToString() ?? string.Empty);
    }

    /// <summary>
    /// The shared factory already sets FileStorage:RootPath in memory, which outranks UseSetting, so a per-test
    /// storage root has to be layered on top the same way.
    /// </summary>
    private static void UseStorageRoot(IWebHostBuilder builder, string storageRoot) =>
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["FileStorage:RootPath"] = storageRoot }));

    private WebApplicationFactory<Program> CreateChatFactory(
        int? clamdPort = null,
        string? storageRoot = null,
        bool developmentScanner = false,
        bool relaxedRateLimits = false) =>
        factory.WithWebHostBuilder(builder =>
        {
            // UseSetting, not ConfigureAppConfiguration: Program.cs reads Chat:Persistence:Enabled
            // eagerly while registering services, before app-configuration callbacks are applied.
            builder.UseSetting("Chat:Persistence:Enabled", "true");
            if (relaxedRateLimits)
            {
                builder.UseSetting("Chat:RateLimiting:MessagePermitLimit", "100000");
                builder.UseSetting("Chat:RateLimiting:AttachmentPermitLimit", "100000");
            }

            if (developmentScanner)
            {
                // The Development provider is allowed only in Development/Testing.
                builder.UseSetting("Chat:Attachments:MaxBytes", "1048576");
                builder.UseSetting("FileStorage:Scanner:Provider", "Development");
                UseStorageRoot(builder, storageRoot!);
                return;
            }

            if (clamdPort is null)
            {
                // Attachments stay unusable here, so no scanner adapter is required.
                builder.UseSetting("Chat:Attachments:MaxBytes", "0");
                return;
            }

            builder.UseSetting("Chat:Attachments:MaxBytes", "1048576");
            builder.UseSetting("FileStorage:Scanner:Provider", "ClamAv");
            builder.UseSetting("FileStorage:Scanner:Host", "127.0.0.1");
            builder.UseSetting("FileStorage:Scanner:Port", clamdPort.Value.ToString());
            builder.UseSetting("FileStorage:Scanner:TimeoutSeconds", "5");
            UseStorageRoot(builder, storageRoot!);
        });

    private static HubConnection BuildHub(
        WebApplicationFactory<Program> chatFactory,
        string token,
        ConcurrentQueue<JsonElement> sink,
        HttpTransportType transport = HttpTransportType.WebSockets)
    {
        var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(chatFactory.Server.BaseAddress, "/hubs/chat"), options =>
            {
                options.Transports = transport;
                options.HttpMessageHandlerFactory = _ => chatFactory.Server.CreateHandler();
                options.WebSocketFactory = async (context, cancellationToken) =>
                {
                    // The real client attaches the bearer to the socket request; a TestServer
                    // socket client does not, so do it here.
                    var socketClient = chatFactory.Server.CreateWebSocketClient();
                    socketClient.ConfigureRequest = request =>
                        request.Headers.Authorization = new Microsoft.Extensions.Primitives.StringValues($"Bearer {token}");
                    return await socketClient.ConnectAsync(context.Uri, cancellationToken);
                };
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
        hub.On<JsonElement>("chatEvent", chatEvent => sink.Enqueue(chatEvent.Clone()));
        hub.On<JsonElement>("chatReaction", change => sink.Enqueue(
            JsonSerializer.SerializeToElement(new { eventType = "chatReaction", payload = change })));
        hub.On<JsonElement>("chatTyping", typing => sink.Enqueue(
            JsonSerializer.SerializeToElement(new { eventType = "chatTyping", payload = typing })));
        hub.Closed += error =>
        {
            sink.Enqueue(JsonSerializer.SerializeToElement(new { eventType = "hub.closed", error = error?.Message }));
            return Task.CompletedTask;
        };
        return hub;
    }

    private static async Task WaitForCountAsync(
        ConcurrentQueue<JsonElement> events,
        string eventType,
        int count,
        CancellationToken ct)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (events.Count(e => e.GetProperty("eventType").GetString() == eventType) >= count)
            {
                return;
            }

            await Task.Delay(50, ct);
        }

        throw new TimeoutException($"Fewer than {count} '{eventType}' events were delivered within 10 seconds.");
    }

    private static async Task<JsonElement> WaitForEventAsync(
        ConcurrentQueue<JsonElement> events,
        string eventType,
        CancellationToken ct)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
        while (DateTimeOffset.UtcNow < deadline)
        {
            foreach (var chatEvent in events)
            {
                if (chatEvent.GetProperty("eventType").GetString() == eventType)
                {
                    return chatEvent;
                }
            }

            await Task.Delay(50, ct);
        }

        throw new TimeoutException(
            $"No '{eventType}' event was delivered over SignalR within 10 seconds. Received: [{string.Join("; ", events.Select(e => e.ToString()))}]");
    }

    private static async Task<(HttpStatusCode Status, JsonElement Body)> CallAsync(
        HttpClient http,
        ChatUser? user,
        HttpMethod method,
        string path,
        object? body,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, $"/api/internal/v1/chat/{path}");
        if (user is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", user.Token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        using var response = await http.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        using var document = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "null" : text);
        return (response.StatusCode, document.RootElement.Clone());
    }

    private async Task<(ChatUser Alice, ChatUser Bob, ChatUser Carol, ChatUser Outsider, ChatUser Dave)> PrepareUsersAsync(
        WebApplicationFactory<Program> chatFactory,
        CancellationToken ct)
    {
        var users = await CreateUsersAsync(
            chatFactory,
            [("Alice", true), ("Bob", true), ("Carol", true), ("Outsider", false), ("Dave", true)],
            ct);
        return (users[0], users[1], users[2], users[3], users[4]);
    }

    private async Task<IReadOnlyList<ChatUser>> CreateUsersAsync(
        WebApplicationFactory<Program> chatFactory,
        IReadOnlyList<(string Name, bool GrantChat)> specs,
        CancellationToken ct)
    {
        await factory.EnsureIdentitySeedAsync(ct);
        await using var scope = chatFactory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var issuer = scope.ServiceProvider.GetRequiredService<IHumanAccessTokenIssuer>();
        var now = DateTimeOffset.UtcNow;

        ChatUser NewUser(string name, bool grantChat)
        {
            var id = Guid.NewGuid();
            var email = $"chat-e2e-{id:N}@example.test";
            // Every Active employee may use Chat (D-028); a Deactivated one may not.
            database.Employees.Add(new OrgEmployee
            {
                Id = id,
                EmployeeNumber = id.ToString("N"),
                DisplayName = $"{name} E2E",
                WorkEmail = email,
                EmploymentStatus = grantChat ? EmploymentStatus.Active : EmploymentStatus.Deactivated,
                HiredAt = now,
                ActivatedAt = now,
                CreatedAt = now,
                UpdatedAt = now,
            });
            database.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
            {
                Id = Guid.NewGuid(),
                EmployeeId = id,
                IdentityProvider = HumanAccess.TemporaryProvider,
                TenantId = null,
                SubjectId = id.ToString(),
                LinkedAt = now,
            });
            return new ChatUser(id, issuer.Issue(id, now));
        }

        var users = specs.Select(spec => NewUser(spec.Name, spec.GrantChat)).ToArray();
        await database.SaveChangesAsync(ct);
        return users;
    }
}
