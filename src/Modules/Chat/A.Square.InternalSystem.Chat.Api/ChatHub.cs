using A.Square.InternalSystem.Authorization;
using A.Square.InternalSystem.Chat.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace A.Square.InternalSystem.Chat.Api;

[Authorize(Policy = InternalCapabilities.ChatUse)]
public sealed class ChatHub(
    IChatActorResolver actorResolver,
    IChatRealtimeMembership membership,
    ILogger<ChatHub> logger) : Hub
{
    private static int _joinDeprecationLogged;
    private static int _leaveDeprecationLogged;

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.Identity?.IsAuthenticated is not true)
        {
            Context.Abort();
            return;
        }

        var actor = await actorResolver.ResolveAsync(Context.User, Context.ConnectionAborted);
        if (actor is null)
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            ChatRequestIdentity.UserGroup(actor.EmployeeId),
            Context.ConnectionAborted);

        await base.OnConnectedAsync();

        var expiration = Context.User?.FindFirst("exp")?.Value;
        if (long.TryParse(expiration, out var unixSeconds))
        {
            var expiresAt = DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
            var delay = expiresAt - DateTimeOffset.UtcNow;
            if (delay <= TimeSpan.Zero)
            {
                Context.Abort();
                return;
            }

            _ = AbortWhenExpiredAsync(delay);
        }
    }

    private async Task AbortWhenExpiredAsync(TimeSpan delay)
    {
        try
        {
            await Task.Delay(delay);
            Context.Abort();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>
    /// Deprecated no-op for one release. Membership is still validated; conversation SignalR groups
    /// are no longer joined. Delivery is via per-user groups joined in <see cref="OnConnectedAsync"/>.
    /// </summary>
    public async Task JoinConversation(Guid conversationId, CancellationToken cancellationToken = default)
    {
        var actor = await actorResolver.ResolveAsync(Context.User!, cancellationToken);
        if (actor is null)
        {
            Context.Abort();
            return;
        }

        var chatActor = new ChatActor(actor.EmployeeId, actor.DisplayName);
        if (!await membership.IsActiveMemberAsync(chatActor, conversationId, cancellationToken))
        {
            throw new HubException("Conversation membership is not available.");
        }

        if (Interlocked.Exchange(ref _joinDeprecationLogged, 1) == 0)
        {
            logger.LogWarning(
                "ChatHub.JoinConversation is deprecated and no longer adds conversation SignalR groups. Remove client calls next release.");
        }
    }

    /// <summary>
    /// Deprecated no-op for one release. Membership is still validated; conversation SignalR groups
    /// are no longer left (they are never joined after Phase 1.5).
    /// </summary>
    public async Task LeaveConversation(Guid conversationId, CancellationToken cancellationToken = default)
    {
        var actor = await actorResolver.ResolveAsync(Context.User!, cancellationToken);
        if (actor is null)
        {
            Context.Abort();
            return;
        }

        var chatActor = new ChatActor(actor.EmployeeId, actor.DisplayName);
        if (!await membership.IsActiveMemberAsync(chatActor, conversationId, cancellationToken))
        {
            throw new HubException("Conversation membership is not available.");
        }

        if (Interlocked.Exchange(ref _leaveDeprecationLogged, 1) == 0)
        {
            logger.LogWarning(
                "ChatHub.LeaveConversation is deprecated and is a no-op. Remove client calls next release.");
        }
    }

    private static string GroupName(Guid conversationId) => $"chat:{conversationId:D}";

    internal static string Group(Guid conversationId) => GroupName(conversationId);
}
