using A.Square.InternalSystem.Chat.Application;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace A.Square.InternalSystem.Chat.Api;

internal sealed class SignalRChatEventPublisher(
    IHubContext<ChatHub> hub,
    IChatRealtimeAudience audience,
    ILogger<SignalRChatEventPublisher> logger) : IChatEventPublisher
{
    public async ValueTask PublishAsync(ChatRealtimeEvent realtimeEvent, CancellationToken cancellationToken = default)
    {
        try
        {
            // Connections join this group only after ChatHub has checked the
            // caller's active local employee membership. This avoids deriving
            // realtime identities from provider tenant/object identifiers.
            await audience.ListActiveUserIdsAsync(realtimeEvent.ConversationId, cancellationToken);
            await hub.Clients.Group(ChatHub.Group(realtimeEvent.ConversationId))
                .SendAsync("chatEvent", realtimeEvent, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // The durable chat event row is the source of truth. A transient SignalR
            // failure must not turn a committed command into a false failure.
            logger.LogWarning(
                "Chat realtime fan-out failed after commit with {FailureType}.",
                exception.GetType().Name);
        }
    }
}
