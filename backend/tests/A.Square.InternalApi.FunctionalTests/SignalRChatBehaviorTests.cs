using System.Net;
using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Host;
using A.Square.InternalApi.Modules.Chat.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Http.Connections;

namespace A.Square.InternalApi.FunctionalTests;

public sealed class SignalRChatBehaviorTests
{
    private static readonly Guid ConversationId = Guid.Parse("50000000-0000-0000-0000-000000000001");
    private static readonly Guid TenantAlice = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid ObjectAlice = Guid.Parse("40000000-0000-0000-0000-000000000001");
    private static readonly Guid TenantBob = Guid.Parse("30000000-0000-0000-0000-000000000002");
    private static readonly Guid ObjectBob = Guid.Parse("40000000-0000-0000-0000-000000000002");

    [Fact]
    public async Task Anonymous_signalr_connection_is_rejected()
    {
        using var factory = new SignalRTestWebApplicationFactory();
        await using var connection = CreateConnection(factory, null, TenantAlice, ObjectAlice);

        await Assert.ThrowsAnyAsync<Exception>(() => connection.StartAsync());
    }

    [Fact]
    public async Task Signalr_join_requires_server_checked_membership()
    {
        using var factory = new SignalRTestWebApplicationFactory();
        factory.Membership.Allow = false;
        using (var http = factory.CreateClient())
        {
            AddActorHeaders(http, "alice", TenantAlice, ObjectAlice);
            using var response = await http.GetAsync("/api/internal/v1/chat/conversations");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
        await using var connection = CreateConnection(factory, "alice", TenantAlice, ObjectAlice);

        await connection.StartAsync();
        await Assert.ThrowsAsync<HubException>(() => connection.InvokeAsync(
            "JoinConversation",
            ConversationId));
    }

    [Fact]
    public async Task Server_derived_user_audience_revokes_existing_member_delivery_and_reconnects()
    {
        using var factory = new SignalRTestWebApplicationFactory();
        factory.Audience.SetActive(TenantAlice, ObjectAlice, TenantBob, ObjectBob);
        await using var alice = CreateConnection(factory, "alice", TenantAlice, ObjectAlice);
        await using var bob = CreateConnection(factory, "bob", TenantBob, ObjectBob);
        await alice.StartAsync();
        await bob.StartAsync();

        var firstAlice = NewEventSource(alice);
        var firstBob = NewEventSource(bob);
        await PublishAsync(factory, "message.created");
        await firstAlice.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await firstBob.Task.WaitAsync(TimeSpan.FromSeconds(2));

        factory.Audience.SetActive(TenantAlice, ObjectAlice);
        var revokedBob = NewEventSource(bob);
        await PublishAsync(factory, "message.updated");
        await Task.Delay(250);
        Assert.False(revokedBob.Task.IsCompleted);

        await bob.StopAsync();
        factory.Audience.SetActive(TenantAlice, ObjectAlice, TenantBob, ObjectBob);
        await bob.StartAsync();
        var reconnectedBob = NewEventSource(bob);
        await PublishAsync(factory, "message.deleted");
        await reconnectedBob.Task.WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task Expired_authenticated_connection_is_aborted()
    {
        using var factory = new SignalRTestWebApplicationFactory();
        var closed = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var connection = CreateConnection(
            factory,
            "expiring",
            TenantAlice,
            ObjectAlice,
            DateTimeOffset.UtcNow.AddSeconds(5));
        connection.Closed += exception =>
        {
            closed.TrySetResult(exception);
            return Task.CompletedTask;
        };

        await connection.StartAsync();
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(8));
    }

    private static TaskCompletionSource<ChatRealtimeEvent> NewEventSource(HubConnection connection)
    {
        var source = new TaskCompletionSource<ChatRealtimeEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<ChatRealtimeEvent>("chatEvent", value =>
        {
            source.TrySetResult(value);
        });
        return source;
    }

    private static async Task PublishAsync(SignalRTestWebApplicationFactory factory, string eventType)
    {
        using var scope = factory.Services.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IChatEventPublisher>();
        await publisher.PublishAsync(
            new ChatRealtimeEvent(
                ConversationId,
                eventType,
                null,
                TenantAlice,
                ObjectAlice,
                DateTimeOffset.UtcNow));
    }

    private static HubConnection CreateConnection(
        SignalRTestWebApplicationFactory factory,
        string? identity,
        Guid tenantId,
        Guid objectId,
        DateTimeOffset? expiresAt = null)
    {
        return new HubConnectionBuilder()
            .WithUrl(
                new Uri(factory.ClientOptions.BaseAddress, "/hubs/chat"),
                options =>
                {
                    options.Transports = HttpTransportType.LongPolling;
                    options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                    if (identity is not null)
                    {
                        AddActorHeaders(options.Headers, identity, tenantId, objectId);
                    }
                    if (expiresAt is not null)
                    {
                        options.Headers[TestInternalAuthenticationHandler.ExpirationHeader] =
                            expiresAt.Value.ToUnixTimeSeconds().ToString();
                    }
                })
            .Build();
    }

    private static void AddActorHeaders(HttpClient client, string identity, Guid tenantId, Guid objectId)
    {
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.IdentityHeader, identity);
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.TenantHeader, tenantId.ToString("D"));
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.ObjectHeader, objectId.ToString("D"));
        client.DefaultRequestHeaders.Add(TestInternalAuthenticationHandler.BusinessRoleHeader, BusinessRole.Employee.ToString());
    }

    private static void AddActorHeaders(
        IDictionary<string, string> headers,
        string identity,
        Guid tenantId,
        Guid objectId)
    {
        headers[TestInternalAuthenticationHandler.IdentityHeader] = identity;
        headers[TestInternalAuthenticationHandler.TenantHeader] = tenantId.ToString("D");
        headers[TestInternalAuthenticationHandler.ObjectHeader] = objectId.ToString("D");
        headers[TestInternalAuthenticationHandler.BusinessRoleHeader] = BusinessRole.Employee.ToString();
    }
}

internal sealed class SignalRTestWebApplicationFactory : WebApplicationFactory<InternalApiAssemblyMarker>
{
    internal TestChatMembership Membership { get; } = new();

    internal TestChatAudience Audience { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IInternalAuthenticationAdapter, TestInternalAuthenticationAdapter>();
            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestInternalAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = TestInternalAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, TestInternalAuthenticationHandler>(
                    TestInternalAuthenticationHandler.SchemeName,
                    _ => { });
            services.RemoveAll<IChatRealtimeMembership>();
            services.AddSingleton<IChatRealtimeMembership>(Membership);
            services.RemoveAll<IChatActorResolver>();
            services.AddScoped<IChatActorResolver>(sp =>
                (IChatActorResolver)sp.GetRequiredService<ICurrentActorAccessor>());
            services.RemoveAll<IChatRealtimeAudience>();
            services.AddSingleton<IChatRealtimeAudience>(Audience);
        });
    }
}

internal sealed class TestChatMembership : IChatRealtimeMembership
{
    internal bool Allow { get; set; } = true;

    public Task<bool> IsActiveMemberAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        _ = (actor, conversationId, cancellationToken);
        return Task.FromResult(Allow);
    }
}

internal sealed class TestChatAudience : IChatRealtimeAudience
{
    private readonly object _gate = new();
    private HashSet<string> _activeUserIds = new(StringComparer.Ordinal);

    internal void SetActive(params Guid[] ids)
    {
        lock (_gate)
        {
            _activeUserIds = ids
                .Chunk(2)
                .Where(pair => pair.Length == 2)
                .Select(pair => ChatUserIdentity.FromIds(pair[0], pair[1]))
                .ToHashSet(StringComparer.Ordinal);
        }
    }

    public Task<IReadOnlyList<string>> ListActiveUserIdsAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default)
    {
        _ = (conversationId, cancellationToken);
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<string>>(_activeUserIds.ToArray());
        }
    }
}
