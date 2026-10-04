using A.Square.InternalSystem.Chat.Application;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace A.Square.InternalSystem.Chat.Api;

internal sealed class SignalRChatEventPublisher(
    IHubContext<ChatHub> hub,
    IChatRealtimeAudience audience,
    ILogger<SignalRChatEventPublisher> logger) : IChatEventPublisher
{
    public async ValueTask PublishReactionsAsync(ChatReactionsChanged change, CancellationToken cancellationToken = default)
    {
        try
        {
            // Same audience as the message itself: active members whose visibility includes it.
            var userIds = await audience.ListActiveUserIdsAsync(
                change.ConversationId,
                messageSequence: change.MessageSequence,
                cancellationToken: cancellationToken);
            var groups = userIds
                .Where(static id => Guid.TryParse(id, out var employeeId) && employeeId != Guid.Empty)
                .Select(static id => ChatRequestIdentity.UserGroup(Guid.Parse(id)))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (groups.Length > 0)
            {
                await hub.Clients.Groups(groups).SendAsync("chatReaction", change, cancellationToken);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Chat reaction fan-out failed with {FailureType}.", exception.GetType().Name);
        }
    }

    public async ValueTask PublishUnreadChangedAsync(ChatUnreadChanged change, CancellationToken cancellationToken = default)
    {
        try
        {
            // Personal state: only the actor's own devices (their user group) ever receive it.
            if (change.EmployeeId != Guid.Empty)
            {
                await hub.Clients.Group(ChatRequestIdentity.UserGroup(change.EmployeeId))
                    .SendAsync("chatUnread", change, cancellationToken);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Chat unread-flag fan-out failed with {FailureType}.", exception.GetType().Name);
        }
    }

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

            if (userGroups.Length == 0)
            {
                return;
            }

            var redaction = realtimeEvent.ReplyRedaction;
            if (redaction is null)
            {
                await hub.Clients.Groups(userGroups)
                    .SendAsync("chatEvent", realtimeEvent, cancellationToken);
                return;
            }

            // A reply quotes an earlier message. Members who joined after that message must not receive its quote,
            // so they get the redacted variant; everyone who can see the quoted message gets the full event.
            var quotedVisibleTo = (await audience.ListActiveUserIdsAsync(
                    realtimeEvent.ConversationId,
                    messageSequence: redaction.TargetSequence,
                    cancellationToken: cancellationToken))
                .ToHashSet(StringComparer.Ordinal);
            var full = userIds.Where(quotedVisibleTo.Contains);
            var redacted = userIds.Where(id => !quotedVisibleTo.Contains(id));
            await SendToUsersAsync(full, realtimeEvent with { ReplyRedaction = null }, cancellationToken);
            await SendToUsersAsync(
                redacted,
                realtimeEvent with { Message = redaction.RedactedMessage, ReplyRedaction = null },
                cancellationToken);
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

    private async Task SendToUsersAsync(
        IEnumerable<string> userIds,
        ChatRealtimeEvent realtimeEvent,
        CancellationToken cancellationToken)
    {
        var groups = userIds
            .Where(static id => Guid.TryParse(id, out var employeeId) && employeeId != Guid.Empty)
            .Select(static id => ChatRequestIdentity.UserGroup(Guid.Parse(id)))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (groups.Length > 0)
        {
            await hub.Clients.Groups(groups).SendAsync("chatEvent", realtimeEvent, cancellationToken);
        }
    }
}
