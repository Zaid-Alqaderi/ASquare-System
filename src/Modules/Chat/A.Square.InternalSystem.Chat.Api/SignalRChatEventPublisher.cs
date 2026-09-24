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
            var userIds = await audience.ListActiveUserIdsAsync(
                realtimeEvent.ConversationId,
                messageSequence: realtimeEvent.EventType.StartsWith("message.", StringComparison.Ordinal)
                    || realtimeEvent.EventType == "read.updated"
                    ? realtimeEvent.Sequence
                    : null,
                alsoIncludeEmployeeId: realtimeEvent.EventType == "conversation.membershipChanged"
                    ? realtimeEvent.AlsoIncludeEmployeeId
                    : null,
                cancellationToken: cancellationToken);
            var userGroups = userIds
                .Where(static id => Guid.TryParse(id, out var employeeId) && employeeId != Guid.Empty)
                .Select(static id => ChatRequestIdentity.UserGroup(Guid.Parse(id)))
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            if (userGroups.Length > 0)
            {
                await hub.Clients.Groups(userGroups)
                    .SendAsync("chatEvent", realtimeEvent, cancellationToken);
            }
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
