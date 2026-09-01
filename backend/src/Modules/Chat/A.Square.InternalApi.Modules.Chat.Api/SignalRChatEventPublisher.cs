using A.Square.InternalApi.Modules.Chat.Application;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace A.Square.InternalApi.Modules.Chat.Api;

internal sealed class SignalRChatEventPublisher(
    IHubContext<ChatHub> hub,
    ILogger<SignalRChatEventPublisher> logger) : IChatEventPublisher
{
    public async ValueTask PublishAsync(ChatRealtimeEvent realtimeEvent, CancellationToken cancellationToken = default)
    {
        try
        {
            await hub.Clients.Group(ChatHub.Group(realtimeEvent.ConversationId))
                .SendAsync("chatEvent", realtimeEvent, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // The durable chat event row is the source of truth. A transient SignalR
            // failure must not turn a committed command into a false failure.
            logger.LogWarning(exception, "Chat realtime fan-out failed after commit.");
        }
    }
}
