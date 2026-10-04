using A.Square.InternalSystem.Persistence.Abstractions;

namespace A.Square.InternalSystem.Chat.Infrastructure;

/// <summary>
/// Configuration under <c>Chat:Notifications</c>. Chat is in-app only (live delivery, replay, unread
/// counts); email through the shared notification outbox is off unless explicitly enabled.
/// </summary>
public sealed class ChatNotificationOptions
{
    public bool EmailEnabled { get; set; }
}

internal static class ChatNotificationTypes
{
    /// <summary>New message delivered in a direct (one-to-one) conversation.</summary>
    public const string DirectMessage = "ChatDirectMessage";

    /// <summary>An employee was added to a group conversation.</summary>
    public const string MemberAdded = "ChatMemberAdded";

    /// <summary>An employee was removed from a group conversation.</summary>
    public const string MemberRemoved = "ChatMemberRemoved";

    /// <summary>Someone @mentioned this employee in a message.</summary>
    public const string Mentioned = "ChatMentioned";
}

internal static class ChatNotificationAggregateTypes
{
    /// <summary>Aggregate type for message-level notifications.</summary>
    public const string ChatMessage = "ChatMessage";

    /// <summary>Aggregate type for membership-level notifications.</summary>
    public const string ChatMembership = "ChatMembership";
}

/// <summary>
/// No-op writer used when Chat infrastructure is assembled without the main Persistence
/// project (e.g., integration tests that register <see cref="INotificationOutboxWriter"/>
/// themselves, or when notifications are deliberately disabled).
/// </summary>
internal sealed class NoopNotificationOutboxWriter : INotificationOutboxWriter
{
    public void Enqueue(
        string notificationType,
        string recipientEmail,
        string aggregateType,
        Guid aggregateId,
        string payloadJson,
        DateTimeOffset now)
    {
        // Intentionally empty: used when no real outbox is registered.
    }
}
