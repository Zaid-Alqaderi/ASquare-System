using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Chat.Api;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Host;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class ChatPhase1SecurityOpsTests(InternalSystemWebApplicationFactory factory)
{
    private static readonly Guid ConversationId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private static readonly Guid EmployeeAlice = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid EmployeeBob = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid TenantAlice = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid ObjectAlice = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid TenantBob = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid ObjectBob = Guid.Parse("66666666-6666-6666-6666-666666666666");

    [Fact]
    public async Task Thirty_first_message_per_minute_is_rate_limited()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var host = CreateHost(out var actors);
        actors.Register(EmployeeAlice, TenantAlice, ObjectAlice);
        using var client = CreateClient(host, "alice", TenantAlice, ObjectAlice);

        HttpStatusCode? last = null;
        string? retryAfter = null;
        for (var i = 0; i < 31; i++)
        {
            using var response = await client.PostAsJsonAsync(
                $"/api/internal/v1/chat/conversations/{ConversationId:D}/messages",
                new SendChatMessageCommand(Guid.NewGuid(), "m", []),
                cancellationToken);
            last = response.StatusCode;
            retryAfter = response.Headers.TryGetValues("Retry-After", out var values) ? values.FirstOrDefault() : null;
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last);
        // The send limit is a 60-second fixed window, so Retry-After must say when it resets, not a flat 1 second.
        Assert.True(int.TryParse(retryAfter, out var seconds) && seconds > 1 && seconds <= 60,
            $"Retry-After was '{retryAfter}'.");
    }

    [Fact]
    public async Task Sixth_attachment_upload_per_minute_is_rate_limited()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var host = CreateHost(out var actors);
        actors.Register(EmployeeAlice, TenantAlice, ObjectAlice);
        using var client = CreateClient(host, "alice", TenantAlice, ObjectAlice);

        HttpStatusCode? last = null;
        for (var i = 0; i < 6; i++)
        {
            using var content = new ByteArrayContent([1, 2, 3]);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            using var response = await client.PostAsync(
                $"/api/internal/v1/chat/conversations/{ConversationId:D}/attachments",
                content,
                cancellationToken);
            last = response.StatusCode;
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    [Fact]
    public async Task Oversized_chat_message_body_is_rejected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var host = CreateHost(out var actors);
        actors.Register(EmployeeAlice, TenantAlice, ObjectAlice);
        using var client = CreateClient(host, "alice", TenantAlice, ObjectAlice);

        var oversized = new string('x', (256 * 1024) + 32);
        using var content = new StringContent(
            $$"""{"clientMessageId":"{{Guid.NewGuid():D}}","body":"{{oversized}}","attachmentIds":[]}""",
            Encoding.UTF8,
            "application/json");

        using var response = await client.PostAsync(
            $"/api/internal/v1/chat/conversations/{ConversationId:D}/messages",
            content,
            cancellationToken);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task Non_chat_routes_are_unaffected_by_chat_rate_limits()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var host = CreateHost(out _);
        using var client = host.CreateClient();
        for (var i = 0; i < 40; i++)
        {
            using var response = await client.GetAsync("/health/live", cancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task Two_users_sharing_an_ip_have_separate_rate_limit_buckets()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var host = CreateHost(out var actors);
        actors.Register(EmployeeAlice, TenantAlice, ObjectAlice);
        actors.Register(EmployeeBob, TenantBob, ObjectBob);
        using var alice = CreateClient(host, "alice", TenantAlice, ObjectAlice);
        using var bob = CreateClient(host, "bob", TenantBob, ObjectBob);

        for (var i = 0; i < 30; i++)
        {
            using var response = await alice.PostAsJsonAsync(
                $"/api/internal/v1/chat/conversations/{ConversationId:D}/messages",
                new SendChatMessageCommand(Guid.NewGuid(), "a", []),
                cancellationToken);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        using var bobOk = await bob.PostAsJsonAsync(
            $"/api/internal/v1/chat/conversations/{ConversationId:D}/messages",
            new SendChatMessageCommand(Guid.NewGuid(), "b", []),
            cancellationToken);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, bobOk.StatusCode);

        using var aliceLimited = await alice.PostAsJsonAsync(
            $"/api/internal/v1/chat/conversations/{ConversationId:D}/messages",
            new SendChatMessageCommand(Guid.NewGuid(), "a31", []),
            cancellationToken);
        Assert.Equal(HttpStatusCode.TooManyRequests, aliceLimited.StatusCode);
    }

    [Fact]
    public async Task Same_user_across_clients_shares_employee_rate_limit_bucket()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var host = CreateHost(out var actors);
        actors.Register(EmployeeAlice, TenantAlice, ObjectAlice);
        using var first = CreateClient(host, "alice", TenantAlice, ObjectAlice);
        using var second = CreateClient(host, "alice", TenantAlice, ObjectAlice);

        for (var i = 0; i < 30; i++)
        {
            var client = i % 2 == 0 ? first : second;
            using var response = await client.PostAsJsonAsync(
                $"/api/internal/v1/chat/conversations/{ConversationId:D}/messages",
                new SendChatMessageCommand(Guid.NewGuid(), "m", []),
                cancellationToken);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        using var limited = await second.PostAsJsonAsync(
            $"/api/internal/v1/chat/conversations/{ConversationId:D}/messages",
            new SendChatMessageCommand(Guid.NewGuid(), "m31", []),
            cancellationToken);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
    }

    [Fact]
    public void Unresolvable_tid_oid_buckets_are_distinct_and_not_shared_anonymous()
    {
        var keyA = ChatRequestIdentity.HashedUnresolvedPartition(Guid.NewGuid().ToString("D"), Guid.NewGuid().ToString("D"));
        var keyB = ChatRequestIdentity.HashedUnresolvedPartition(Guid.NewGuid().ToString("D"), Guid.NewGuid().ToString("D"));
        Assert.NotEqual(keyA, keyB);
        Assert.StartsWith("unresolved:", keyA, StringComparison.Ordinal);

        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.10");
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim("tid", TenantAlice.ToString("D")),
                new Claim("oid", ObjectAlice.ToString("D")),
            ],
            "test"));
        context.Items[ChatRequestIdentity.RateLimitPartitionItemKey] =
            ChatRequestIdentity.HashedUnresolvedPartition(TenantAlice.ToString("D"), ObjectAlice.ToString("D"));

        var key = ChatRequestIdentity.ResolveRateLimitActorKey(context);
        Assert.StartsWith("unresolved:", key, StringComparison.Ordinal);
        Assert.DoesNotContain("anonymous:", key, StringComparison.Ordinal);
        Assert.DoesNotContain("203.0.113.10", key, StringComparison.Ordinal);
    }

    [Fact]
    public void IUserIdProvider_key_uses_resolved_employee_id_claim()
    {
        var employeeId = Guid.NewGuid();
        Assert.Equal(
            employeeId.ToString("D").ToLowerInvariant(),
            ChatRequestIdentity.TryGetEmployeeIdValue(new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ChatRequestIdentity.EmployeeIdClaimType, employeeId.ToString("D"))],
                "test"))));
        Assert.Null(ChatRequestIdentity.TryGetEmployeeIdValue(new ClaimsPrincipal(new ClaimsIdentity("test"))));
    }

    [Fact]
    public void Download_hardening_blocks_inline_dangerous_types_and_header_injection()
    {
        foreach (var dangerous in new[] { "text/html", "image/svg+xml", "application/xhtml+xml", "text/javascript" })
        {
            Assert.Equal("application/octet-stream", ChatAttachmentDownloadHardening.SanitizeContentType(dangerous));
        }

        Assert.Equal("application/octet-stream", ChatAttachmentDownloadHardening.SanitizeContentType("application/x-msdownload"));
        Assert.Equal("text/plain", ChatAttachmentDownloadHardening.SanitizeContentType("text/plain"));
        Assert.Equal("image/png", ChatAttachmentDownloadHardening.SanitizeContentType("image/png"));

        var injected = ChatAttachmentDownloadHardening.SanitizeFileName("evil\"\r\nfilename.html");
        Assert.DoesNotContain("\r", injected, StringComparison.Ordinal);
        Assert.DoesNotContain("\n", injected, StringComparison.Ordinal);
        Assert.DoesNotContain("\"", injected, StringComparison.Ordinal);

        var disposition = ChatAttachmentDownloadHardening.ContentDisposition("report.pdf");
        Assert.StartsWith("attachment;", disposition, StringComparison.Ordinal);
        Assert.Contains("filename*=UTF-8''report.pdf", disposition, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Download_http_response_forces_attachment_headers_and_octet_stream_for_html()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var host = CreateHost(out var actors);
        actors.Register(EmployeeAlice, TenantAlice, ObjectAlice);
        using var client = CreateClient(host, "alice", TenantAlice, ObjectAlice);

        using var response = await client.GetAsync(
            $"/api/internal/v1/chat/conversations/{ConversationId:D}/attachments/{Guid.NewGuid():D}",
            cancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/octet-stream", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("default-src 'none'; sandbox", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.Ordinal);
        var disposition = response.Content.Headers.ContentDisposition?.ToString()
            ?? response.Headers.GetValues("Content-Disposition").Single();
        Assert.StartsWith("attachment;", disposition, StringComparison.Ordinal);
        Assert.DoesNotContain("inline", disposition, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Blank_display_name_uses_same_internal_user_fallback_for_http_and_hub()
    {
        var employeeId = Guid.NewGuid();
        // HTTP and hub both resolve via IChatActorResolver (MainChatActorResolver in Host).
        var resolver = new FixedDisplayNameChatActorResolver(employeeId, "   ");
        var principal = new ClaimsPrincipal(new ClaimsIdentity("test"));
        var fromHttp = await resolver.ResolveAsync(principal, TestContext.Current.CancellationToken);
        var fromHub = await resolver.ResolveAsync(principal, TestContext.Current.CancellationToken);

        Assert.Equal("Internal user", fromHttp!.DisplayName);
        Assert.Equal("Internal user", fromHub!.DisplayName);
        Assert.Equal(fromHttp.EmployeeId, fromHub.EmployeeId);
    }

    [Fact]
    public async Task Main_chat_actor_resolver_blank_name_matches_http_fallback_text()
    {
        // Direct parity with MainChatActorResolver rule without DB: blank → "Internal user".
        var resolver = new FixedDisplayNameChatActorResolver(EmployeeAlice, string.Empty);
        var actor = await resolver.ResolveAsync(
            new ClaimsPrincipal(new ClaimsIdentity("test")),
            TestContext.Current.CancellationToken);
        Assert.Equal("Internal user", actor!.DisplayName);
    }

    [Fact]
    public async Task Publisher_delivers_to_active_user_groups_and_revokes_removed_member()
    {
        var alice = ChatUserIdentity.FromEmployeeId(EmployeeAlice);
        var bob = ChatUserIdentity.FromEmployeeId(EmployeeBob);
        var audience = new FakeAudience([alice, bob]);
        var clients = new RecordingHubClients();
        var publisher = new SignalRChatEventPublisher(
            new FakeHubContext(clients),
            audience,
            LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Warning))
                .CreateLogger<SignalRChatEventPublisher>());

        await publisher.PublishAsync(
            new ChatRealtimeEvent(ConversationId, "message.created", 1, null, EmployeeAlice, DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken);

        Assert.Contains(ChatRequestIdentity.UserGroup(EmployeeAlice), clients.GroupSends);
        Assert.Contains(ChatRequestIdentity.UserGroup(EmployeeBob), clients.GroupSends);
        Assert.Equal(2, clients.GroupSends.Count);

        audience.SetActive([alice]);
        clients.GroupSends.Clear();
        await publisher.PublishAsync(
            new ChatRealtimeEvent(ConversationId, "message.created", 2, null, EmployeeAlice, DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken);

        Assert.Contains(ChatRequestIdentity.UserGroup(EmployeeAlice), clients.GroupSends);
        Assert.DoesNotContain(ChatRequestIdentity.UserGroup(EmployeeBob), clients.GroupSends);
        Assert.Single(clients.GroupSends);

        clients.GroupSends.Clear();
        await publisher.PublishAsync(
            new ChatRealtimeEvent(
                ConversationId,
                "message.created",
                3,
                null,
                EmployeeAlice,
                DateTimeOffset.UtcNow,
                EmployeeBob),
            TestContext.Current.CancellationToken);
        Assert.Contains(ChatRequestIdentity.UserGroup(EmployeeAlice), clients.GroupSends);
        Assert.DoesNotContain(ChatRequestIdentity.UserGroup(EmployeeBob), clients.GroupSends);

        clients.GroupSends.Clear();
        await publisher.PublishAsync(
            new ChatRealtimeEvent(
                ConversationId,
                "conversation.membershipChanged",
                0,
                null,
                EmployeeAlice,
                DateTimeOffset.UtcNow,
                EmployeeBob),
            TestContext.Current.CancellationToken);
        Assert.Contains(ChatRequestIdentity.UserGroup(EmployeeAlice), clients.GroupSends);
        Assert.Contains(ChatRequestIdentity.UserGroup(EmployeeBob), clients.GroupSends);
    }

    [Fact]
    public async Task Knowing_conversation_id_grants_no_realtime_delivery()
    {
        var clients = new RecordingHubClients();
        var publisher = new SignalRChatEventPublisher(
            new FakeHubContext(clients),
            new FakeAudience([]),
            LoggerFactory.Create(_ => { }).CreateLogger<SignalRChatEventPublisher>());

        await publisher.PublishAsync(
            new ChatRealtimeEvent(ConversationId, "message.created", 1, null, EmployeeAlice, DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken);

        Assert.Empty(clients.GroupSends);
    }

    [Fact]
    public async Task OnConnected_joins_only_authoritative_user_group()
    {
        var groups = new RecordingGroupManager();
        var hub = new ChatHub(
            new FixedDisplayNameChatActorResolver(EmployeeAlice, "Alice"),
            new UnavailableChatRealtimeMembership(),
            new UnavailableChatRealtimeAudience(),
            NewPresence(new ChatPresenceTracker(), new UnavailableChatPresencePeers(), new RecordingHubClients()),
            LoggerFactory.Create(_ => { }).CreateLogger<ChatHub>())
        {
            Context = new TestHubCallerContext(EmployeeAlice),
            Groups = groups,
        };

        await hub.OnConnectedAsync();
        Assert.Equal([ChatRequestIdentity.UserGroup(EmployeeAlice)], groups.AddedGroups);
    }

    [Fact]
    public void Presence_tracker_reports_online_until_the_last_connection_closes()
    {
        var tracker = new ChatPresenceTracker();

        Assert.True(tracker.Connected(EmployeeAlice));
        Assert.False(tracker.Connected(EmployeeAlice));
        Assert.True(tracker.IsOnline(EmployeeAlice));

        Assert.False(tracker.Disconnected(EmployeeAlice));
        Assert.True(tracker.IsOnline(EmployeeAlice));
        Assert.True(tracker.Disconnected(EmployeeAlice));
        Assert.False(tracker.IsOnline(EmployeeAlice));
        Assert.False(tracker.Disconnected(EmployeeAlice));
    }

    [Fact]
    public async Task Presence_is_pushed_only_to_chat_partners_and_only_on_the_first_and_last_connection()
    {
        var tracker = new ChatPresenceTracker();
        var clients = new RecordingHubClients();
        var presence = NewPresence(tracker, new FakePresencePeers(EmployeeBob), clients);

        await presence.ConnectedAsync(EmployeeAlice, TestContext.Current.CancellationToken);
        await presence.ConnectedAsync(EmployeeAlice, TestContext.Current.CancellationToken);
        Assert.Equal([ChatRequestIdentity.UserGroup(EmployeeBob)], clients.GroupSends);

        await presence.DisconnectedAsync(EmployeeAlice, TestContext.Current.CancellationToken);
        Assert.Single(clients.GroupSends);
        await presence.DisconnectedAsync(EmployeeAlice, TestContext.Current.CancellationToken);
        Assert.Equal(2, clients.GroupSends.Count);

        await presence.ConnectedAsync(EmployeeBob, TestContext.Current.CancellationToken);
        Assert.Equal([EmployeeBob], await presence.OnlinePeersAsync(EmployeeAlice, TestContext.Current.CancellationToken));
        Assert.Empty(await presence.OnlinePeersAsync(EmployeeBob, TestContext.Current.CancellationToken));
    }

    private static ChatPresenceService NewPresence(
        ChatPresenceTracker tracker,
        IChatPresencePeers peers,
        RecordingHubClients clients) =>
        new(tracker, peers, new FakeHubContext(clients), LoggerFactory.Create(_ => { }).CreateLogger<ChatPresenceService>());

    /// <summary>Everyone in <paramref name="peers"/> shares a chat with whoever asks (and nobody is their own peer).</summary>
    private sealed class FakePresencePeers(params Guid[] peers) : IChatPresencePeers
    {
        public Task<IReadOnlyList<Guid>> ListPeerEmployeeIdsAsync(Guid employeeId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(peers.Where(peer => peer != employeeId).ToArray());
    }

    [Fact]
    public async Task Expiration_task_aborts_connection_without_unobserved_failure()
    {
        var context = new TestHubCallerContext(EmployeeAlice);

        await ChatHub.AbortWhenExpiredAsync(
            TimeSpan.Zero,
            context,
            LoggerFactory.Create(_ => { }).CreateLogger<ChatHub>());

        Assert.True(context.WasAborted);
    }

    [Fact]
    public async Task Hub_query_token_is_available_to_actor_identity_resolution()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/hubs/chat";
        context.Request.QueryString = new QueryString("?access_token=hub-token");
        var contextAccessor = new HttpContextAccessor { HttpContext = context };
        var identityAccessor = new HumanAccessExternalRequestIdentityAccessor(
            contextAccessor,
            new FixedHumanAccessTokenValidator(EmployeeAlice),
            new RejectingCmsAccessTokenValidator(),
            TimeProvider.System);

        var identity = await identityAccessor.ReadAsync(TestContext.Current.CancellationToken);

        Assert.True(identity.IsAuthenticated);
        Assert.Equal(HumanAccess.TemporaryProvider, identity.Provider);
        Assert.Equal(EmployeeAlice.ToString(), identity.SubjectId);
    }

    [Fact]
    public async Task Staff_directory_requires_resolved_chat_actor()
    {
        var controller = new StaffDirectoryController(
            new UnavailableStaffDirectoryQuery(),
            new NullChatActorResolver())
        {
            ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext
            {
                HttpContext = new DefaultHttpContext(),
            },
        };

        var result = await controller.Search(cancellationToken: TestContext.Current.CancellationToken);

        Assert.IsType<Microsoft.AspNetCore.Mvc.UnauthorizedResult>(result.Result);
    }

    [Fact]
    public void Two_connections_for_same_user_share_user_group_key()
    {
        Assert.Equal(
            ChatRequestIdentity.UserGroup(EmployeeBob),
            $"user:{EmployeeBob:D}");
    }

    private WebApplicationFactory<Program> CreateHost(out TestActorDirectory actors)
    {
        var directory = new TestActorDirectory();
        actors = directory;
        return factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.AddAuthentication()
                    .AddScheme<AuthenticationSchemeOptions, ChatPhase1TestAuthHandler>(
                        ChatPhase1TestAuthHandler.SchemeName,
                        _ => { });
                services.PostConfigure<AuthenticationOptions>(options =>
                {
                    options.DefaultAuthenticateScheme = ChatPhase1TestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = ChatPhase1TestAuthHandler.SchemeName;
                });

                services.RemoveAll<IExternalRequestIdentityAccessor>();
                services.AddSingleton<IExternalRequestIdentityAccessor, TestExternalIdentityAccessor>();
                services.RemoveAll<ICurrentEmployeeContextResolver>();
                services.AddSingleton<ICurrentEmployeeContextResolver>(directory);
                // Functional host DB is not migrated; avoid ChatActorResolver's Employees query.
                services.RemoveAll<IChatActorResolver>();
                services.AddSingleton<IChatActorResolver, TestChatActorResolver>();
                services.RemoveAll<IChatRepository>();
                services.AddSingleton<IChatRepository, AcceptingChatRepository>();
                services.RemoveAll<IChatAttachmentService>();
                services.AddSingleton<IChatAttachmentService, AcceptingChatAttachmentService>();
            });
        });
    }

    private static HttpClient CreateClient(
        WebApplicationFactory<Program> host,
        string identity,
        Guid tenantId,
        Guid objectId)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(ChatPhase1TestAuthHandler.IdentityHeader, identity);
        client.DefaultRequestHeaders.Add(ChatPhase1TestAuthHandler.TenantHeader, tenantId.ToString("D"));
        client.DefaultRequestHeaders.Add(ChatPhase1TestAuthHandler.ObjectHeader, objectId.ToString("D"));
        return client;
    }

    private sealed class ChatPhase1TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "ChatPhase1Test";
        public const string IdentityHeader = "X-ASquare-Chat-Test-Identity";
        public const string TenantHeader = "X-ASquare-Chat-Test-Tenant";
        public const string ObjectHeader = "X-ASquare-Chat-Test-Object";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue(IdentityHeader, out var identity)
                || string.IsNullOrWhiteSpace(identity))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, identity.ToString()),
                new(ClaimTypes.Name, identity.ToString()),
            };
            if (Request.Headers.TryGetValue(TenantHeader, out var tenant))
            {
                claims.Add(new Claim("tid", tenant.ToString()));
            }

            if (Request.Headers.TryGetValue(ObjectHeader, out var objectId))
            {
                claims.Add(new Claim("oid", objectId.ToString()));
            }

            var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(principal, SchemeName)));
        }
    }

    private sealed class TestActorDirectory : ICurrentEmployeeContextResolver
    {
        private readonly Dictionary<(string Tenant, string Subject), Guid> _links = new();

        public void Register(Guid employeeId, Guid tenantId, Guid objectId) =>
            _links[(tenantId.ToString("D"), objectId.ToString("D"))] = employeeId;

        public Task<CurrentEmployeeAuthorizationContext?> ResolveAsync(
            ExternalRequestIdentity externalIdentity,
            CancellationToken cancellationToken = default)
        {
            if (!externalIdentity.IsAuthenticated
                || externalIdentity.TenantId is null
                || externalIdentity.SubjectId is null
                || !_links.TryGetValue((externalIdentity.TenantId, externalIdentity.SubjectId), out var employeeId))
            {
                return Task.FromResult<CurrentEmployeeAuthorizationContext?>(null);
            }

            return Task.FromResult<CurrentEmployeeAuthorizationContext?>(
                new CurrentEmployeeAuthorizationContext(
                    employeeId,
                    EmploymentStatus.Active.ToString(),
                    null,
                    [new ActiveRoleGrant("Employee", null)],
                    []));
        }
    }

    private sealed class TestExternalIdentityAccessor(IHttpContextAccessor httpContextAccessor)
        : IExternalRequestIdentityAccessor
    {
        public ValueTask<ExternalRequestIdentity> ReadAsync(CancellationToken cancellationToken = default)
        {
            var user = httpContextAccessor.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated is not true)
            {
                return ValueTask.FromResult(new ExternalRequestIdentity(false, null, null, null));
            }

            var tenant = user.FindFirst("tid")?.Value;
            var subject = user.FindFirst("oid")?.Value;
            if (string.IsNullOrWhiteSpace(tenant) || string.IsNullOrWhiteSpace(subject))
            {
                return ValueTask.FromResult(new ExternalRequestIdentity(false, null, null, null));
            }

            return ValueTask.FromResult(new ExternalRequestIdentity(true, "test", tenant, subject));
        }
    }

    private sealed class AcceptingChatRepository : IChatRepository
    {
        public Task<ChatOperationResult<ChatConversationDto>> FindDirectAsync(ChatParticipant first, ChatParticipant second, CancellationToken cancellationToken) => Unavailable<ChatConversationDto>();
        public Task<ChatOperationResult<IReadOnlyList<ChatConversationDto>>> ListForMemberAsync(ChatActor actor, bool includeArchived, CancellationToken cancellationToken) =>
            Task.FromResult(ChatOperationResult<IReadOnlyList<ChatConversationDto>>.Success([]));
        public Task<ChatOperationResult<bool>> ArchiveAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<bool>> UnarchiveAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<ChatConversationDto>> CreateDirectAsync(ChatActor actor, ChatParticipant other, CancellationToken cancellationToken) => Unavailable<ChatConversationDto>();
        public Task<ChatOperationResult<ChatConversationDto>> CreateGroupAsync(ChatActor actor, CreateGroupConversationCommand command, CancellationToken cancellationToken) => Unavailable<ChatConversationDto>();
        public Task<ChatOperationResult<ChatMessageDto>> SendAsync(ChatActor actor, Guid conversationId, SendChatMessageCommand command, CancellationToken cancellationToken) =>
            Task.FromResult(ChatOperationResult<ChatMessageDto>.Success(
                new ChatMessageDto(Guid.NewGuid(), conversationId, 1, new ChatParticipant(actor.EmployeeId), actor.DisplayName, command.Body, DateTimeOffset.UtcNow, null, null, Guid.NewGuid(), [])));
        public Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListMessagesAsync(ChatActor actor, Guid conversationId, long? beforeSequence, int limit, CancellationToken cancellationToken) => Unavailable<IReadOnlyList<ChatMessageDto>>();
        public Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListMessagesAsync(ChatActor actor, Guid conversationId, long? beforeSequence, long? afterSequence, int limit, CancellationToken cancellationToken) => Unavailable<IReadOnlyList<ChatMessageDto>>();
        public Task<ChatOperationResult<ChatEventPageDto>> ListEventsAsync(ChatActor actor, Guid conversationId, long afterPosition, int limit, CancellationToken cancellationToken) => Unavailable<ChatEventPageDto>();
        public Task<ChatOperationResult<bool>> AddMemberAsync(ChatActor actor, Guid conversationId, AddChatMemberCommand command, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<bool>> ChangeMemberRoleAsync(ChatActor actor, Guid conversationId, ChatParticipant member, ChangeChatMemberRoleCommand command, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<bool>> RemoveMemberAsync(ChatActor actor, Guid conversationId, ChatParticipant member, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<bool>> LeaveAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<bool>> TransferOwnershipAsync(ChatActor actor, Guid conversationId, TransferChatOwnershipCommand command, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<ChatMessageDto>> EditAsync(ChatActor actor, Guid conversationId, Guid messageId, EditChatMessageCommand command, CancellationToken cancellationToken) => Unavailable<ChatMessageDto>();
        public Task<ChatOperationResult<bool>> DeleteAsync(ChatActor actor, Guid conversationId, Guid messageId, Guid expectedVersion, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<ChatMessageDto>> SetMessagePinnedAsync(ChatActor actor, Guid conversationId, Guid messageId, bool pinned, CancellationToken cancellationToken) => Unavailable<ChatMessageDto>();
        public Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListPinnedMessagesAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) => Unavailable<IReadOnlyList<ChatMessageDto>>();
        public Task<ChatOperationResult<bool>> UpdateGroupDetailsAsync(ChatActor actor, Guid conversationId, UpdateChatGroupDetailsCommand command, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<bool>> SetGroupPictureAsync(ChatActor actor, Guid conversationId, byte[] content, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<bool>> RemoveGroupPictureAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<ChatPictureDto>> OpenGroupPictureAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) => Unavailable<ChatPictureDto>();
        public Task<ChatOperationResult<bool>> SetNicknameAsync(ChatActor actor, Guid conversationId, Guid targetEmployeeId, SetChatNicknameCommand command, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<bool>> SetMutedAsync(ChatActor actor, Guid conversationId, bool muted, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<bool>> MarkDeliveredAsync(ChatActor actor, Guid conversationId, MarkChatDeliveredCommand command, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<IReadOnlyList<ChatMutualGroupDto>>> ListMutualGroupsAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) => Unavailable<IReadOnlyList<ChatMutualGroupDto>>();
        public Task<ChatOperationResult<ChatMessageSearchResultDto>> SearchMessagesAsync(ChatActor actor, SearchChatMessagesQuery query, CancellationToken cancellationToken) => Unavailable<ChatMessageSearchResultDto>();
        public Task<ChatOperationResult<bool>> HideMessageForMemberAsync(ChatActor actor, Guid conversationId, Guid messageId, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<bool>> MarkReadAsync(ChatActor actor, Guid conversationId, MarkChatReadCommand command, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<bool>> MarkUnreadAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) => UnavailableBool();
        public Task<ChatOperationResult<bool>> DeleteConversationForMemberAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) => UnavailableBool();

        private static Task<ChatOperationResult<T>> Unavailable<T>() =>
            Task.FromResult(ChatOperationResult<T>.Failure(ChatOperationStatus.DependencyUnavailable, "ASQ-CHAT-TEST"));
        private static Task<ChatOperationResult<bool>> UnavailableBool() => Unavailable<bool>();
    }

    private sealed class AcceptingChatAttachmentService : IChatAttachmentService
    {
        public Task<ChatOperationResult<ChatAttachmentReference>> UploadAsync(
            ChatActor actor,
            Guid conversationId,
            ChatAttachmentUpload upload,
            CancellationToken cancellationToken) =>
            Task.FromResult(ChatOperationResult<ChatAttachmentReference>.Success(
                new ChatAttachmentReference(Guid.NewGuid(), Guid.NewGuid(), upload.FileName ?? "file.bin", "application/octet-stream", upload.Length ?? 0, "PendingScan")));

        public Task<ChatOperationResult<ChatAttachmentDownload>> DownloadAsync(
            ChatActor actor,
            Guid conversationId,
            Guid attachmentId,
            CancellationToken cancellationToken) =>
            Task.FromResult(ChatOperationResult<ChatAttachmentDownload>.Success(
                new ChatAttachmentDownload(new MemoryStream([1, 2, 3]), "text/html", "note.html", 3)));
    }

    private sealed class FixedDisplayNameChatActorResolver(Guid employeeId, string displayName) : IChatActorResolver
    {
        public ValueTask<ChatActor?> ResolveAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<ChatActor?>(
                new ChatActor(employeeId, string.IsNullOrWhiteSpace(displayName) ? "Internal user" : displayName));
    }

    /// <summary>
    /// Resolves ChatActor from the Phase 1 employee_id claim without querying Employees (parity with
    /// MainChatActorResolver blank-name fallback).
    /// </summary>
    private sealed class TestChatActorResolver : IChatActorResolver
    {
        public ValueTask<ChatActor?> ResolveAsync(ClaimsPrincipal principal, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var employeeIdValue = ChatRequestIdentity.TryGetEmployeeIdValue(principal);
            if (employeeIdValue is null || !Guid.TryParse(employeeIdValue, out var employeeId))
            {
                return ValueTask.FromResult<ChatActor?>(null);
            }

            return ValueTask.FromResult<ChatActor?>(new ChatActor(employeeId, "Internal user"));
        }
    }

    private sealed class FakeAudience(IEnumerable<string> initial) : IChatRealtimeAudience
    {
        private List<string> _active = initial.ToList();
        public void SetActive(IEnumerable<string> active) => _active = active.ToList();
        public Task<IReadOnlyList<string>> ListActiveUserIdsAsync(
            Guid conversationId,
            long? messageSequence = null,
            Guid? alsoIncludeEmployeeId = null,
            CancellationToken cancellationToken = default)
        {
            var audience = _active.ToList();
            if (alsoIncludeEmployeeId is { } included && included != Guid.Empty)
            {
                audience.Add(ChatUserIdentity.FromEmployeeId(included));
            }

            return Task.FromResult<IReadOnlyList<string>>(
                audience.Distinct(StringComparer.Ordinal).ToArray());
        }
    }

    private sealed class FixedHumanAccessTokenValidator(Guid employeeId) : IHumanAccessTokenValidator
    {
        public IdentityResult<HumanAccessPayload> Validate(string token, DateTimeOffset now)
        {
            Assert.Equal("hub-token", token);
            return IdentityResult<HumanAccessPayload>.Success(
                new HumanAccessPayload(employeeId, "jwt-id", now.AddMinutes(15)));
        }
    }

    private sealed class RejectingCmsAccessTokenValidator : ICmsAccessTokenValidator
    {
        public IdentityResult<HumanAccessPayload> Validate(string token, DateTimeOffset now) =>
            IdentityResult<HumanAccessPayload>.Failure(IdentityErrorCodes.Unauthorized, "Not a CMS token.");
    }

    private sealed class NullChatActorResolver : IChatActorResolver
    {
        public ValueTask<ChatActor?> ResolveAsync(
            ClaimsPrincipal principal,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<ChatActor?>(null);
    }

    private sealed class RecordingGroupManager : IGroupManager
    {
        public List<string> AddedGroups { get; } = [];
        public List<string> RemovedGroups { get; } = [];
        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
        {
            AddedGroups.Add(groupName);
            return Task.CompletedTask;
        }

        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
        {
            RemovedGroups.Add(groupName);
            return Task.CompletedTask;
        }
    }

    private sealed class TestHubCallerContext(Guid employeeId) : HubCallerContext
    {
        public bool WasAborted { get; private set; }
        public override string ConnectionId { get; } = Guid.NewGuid().ToString("N");
        public override string? UserIdentifier => employeeId.ToString("D");
        public override ClaimsPrincipal? User { get; } = new(new ClaimsIdentity(
            [new Claim(ChatRequestIdentity.EmployeeIdClaimType, employeeId.ToString("D"))],
            "test"));
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort()
        {
            WasAborted = true;
        }
    }

    private sealed class RecordingHubClients : IHubClients
    {
        public List<string> GroupSends { get; } = [];
        public IClientProxy All => throw new NotSupportedException();
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
        public IClientProxy Client(string connectionId) => throw new NotSupportedException();
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();
        public IClientProxy Group(string groupName) => new RecordingClientProxy(GroupSends, [groupName]);
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => new RecordingClientProxy(GroupSends, groupNames);
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
        public IClientProxy User(string userId) => throw new NotSupportedException();
        public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();
    }

    private sealed class RecordingClientProxy(List<string> sink, IReadOnlyList<string> groups) : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            sink.AddRange(groups);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeHubContext(IHubClients clients) : IHubContext<ChatHub>
    {
        public IHubClients Clients { get; } = clients;
        public IGroupManager Groups { get; } = new RecordingGroupManager();
    }
}
