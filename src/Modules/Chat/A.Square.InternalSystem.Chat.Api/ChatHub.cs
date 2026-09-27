using A.Square.InternalSystem.Chat.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace A.Square.InternalSystem.Chat.Api;

[Authorize(Policy = ChatAuthorization.Use)]
public sealed class ChatHub(
    IChatActorResolver actorResolver,
    IChatRealtimeMembership membership,
    IChatRealtimeAudience audience,
    ChatPresenceService presence,
    ILogger<ChatHub> logger) : Hub
{
    /// <summary>Client event name for the ephemeral typing indicator.</summary>
    public const string TypingEventName = "chatTyping";

    /// <summary>Minimum spacing of "is typing" pushes per connection and conversation; "stopped" is never throttled.</summary>
    internal const int TypingMinIntervalMilliseconds = 1500;

    /// <summary>
    /// Typing indicator. Ephemeral by design: nothing is stored or replayed, and it goes only to the OTHER active
    /// members of a conversation the caller belongs to. A caller who is not an active member is ignored silently
    /// (no error), so the hub never confirms that a conversation exists.
    /// </summary>
    public async Task SetTyping(Guid conversationId, bool isTyping)
    {
        if (conversationId == Guid.Empty || Context.User is null)
        {
            return;
        }

        var actor = await actorResolver.ResolveAsync(Context.User, Context.ConnectionAborted);
        if (actor is null)
        {
            Context.Abort();
            return;
        }

        var throttleKey = $"typing:{conversationId:N}";
        var nowTicks = Environment.TickCount64;
        if (isTyping)
        {
            if (Context.Items.TryGetValue(throttleKey, out var last)
                && last is long previous
                && nowTicks - previous < TypingMinIntervalMilliseconds)
            {
                return;
            }

            Context.Items[throttleKey] = nowTicks;
        }
        else
        {
            Context.Items.Remove(throttleKey);
        }

        if (!await membership.IsActiveMemberAsync(actor, conversationId, Context.ConnectionAborted))
        {
            return;
        }

        var actorId = ChatUserIdentity.FromActor(actor);
        var userIds = await audience.ListActiveUserIdsAsync(
            conversationId,
            cancellationToken: Context.ConnectionAborted);
        var groups = userIds
            .Where(id => !string.Equals(id, actorId, StringComparison.Ordinal)
                && Guid.TryParse(id, out var employeeId)
                && employeeId != Guid.Empty)
            .Select(static id => ChatRequestIdentity.UserGroup(Guid.Parse(id)))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (groups.Length == 0)
        {
            return;
        }

        await Clients.Groups(groups).SendAsync(
            TypingEventName,
            new ChatTypingEvent(
                conversationId,
                actor.EmployeeId,
                actor.DisplayName,
                isTyping,
                DateTimeOffset.UtcNow),
            Context.ConnectionAborted);
    }

    /// <summary>
    /// Which of the caller's chat partners are online right now. Only people who share an active conversation with the
    /// caller are ever reported; changes after this arrive as <c>chatPresence</c> pushes.
    /// </summary>
    public async Task<IReadOnlyList<Guid>> GetOnlinePeers()
    {
        if (Context.User is null)
        {
            return [];
        }

        var actor = await actorResolver.ResolveAsync(Context.User, Context.ConnectionAborted);
        if (actor is null)
        {
            Context.Abort();
            return [];
        }

        return await presence.OnlinePeersAsync(actor.EmployeeId, Context.ConnectionAborted);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // Only connections that completed OnConnectedAsync were counted.
        if (Context.Items.TryGetValue(PresenceTrackedKey, out _) && Context.Items[PresenceEmployeeKey] is Guid employeeId)
        {
            await presence.DisconnectedAsync(employeeId);
        }

        await base.OnDisconnectedAsync(exception);
    }

    private const string PresenceTrackedKey = "presence:tracked";
    private const string PresenceEmployeeKey = "presence:employee";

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

        Context.Items[PresenceTrackedKey] = true;
        Context.Items[PresenceEmployeeKey] = actor.EmployeeId;
        await presence.ConnectedAsync(actor.EmployeeId);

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

            _ = AbortWhenExpiredAsync(delay, Context, logger);
        }
    }

    internal static async Task AbortWhenExpiredAsync(
        TimeSpan delay,
        HubCallerContext context,
        ILogger logger)
    {
        try
        {
            await Task.Delay(delay, context.ConnectionAborted);
            context.Abort();
        }
        catch (OperationCanceledException) when (context.ConnectionAborted.IsCancellationRequested)
        {
        }
        catch (ObjectDisposedException)
        {
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "Chat connection expiration task failed with {FailureType}.",
                exception.GetType().Name);
        }
    }
}
