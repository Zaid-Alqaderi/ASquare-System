using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Submissions.Domain;

namespace A.Square.InternalSystem.Persistence;

internal sealed class EfNotificationOutboxWriter(IInternalSystemDbSession db) : INotificationOutboxWriter
{
    public void Enqueue(
        string notificationType,
        string recipientEmail,
        string aggregateType,
        Guid aggregateId,
        string payloadJson,
        DateTimeOffset now)
    {
        db.Set<NotificationOutbox>().Add(new NotificationOutbox
        {
            Id = Guid.NewGuid(),
            NotificationType = notificationType,
            Recipient = recipientEmail,
            AggregateType = aggregateType,
            AggregateId = aggregateId,
            PayloadJson = payloadJson,
            Status = NotificationOutboxStatuses.Pending,
            AttemptCount = 0,
            NextAttemptAt = now,
            CreatedAt = now,
        });
    }
}
