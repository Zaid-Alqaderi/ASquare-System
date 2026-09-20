namespace A.Square.InternalSystem.Persistence.Abstractions;

/// <summary>
/// Shared outbox writer. Any module that needs a durable notification intent calls
/// <see cref="Enqueue"/> and then commits its own <see cref="IInternalSystemDbSession"/>
/// transaction. The row is stored atomically with the owning mutation — never as a
/// separate, potentially-inconsistent side effect.
/// </summary>
/// <remarks>
/// <see cref="Enqueue"/> only adds the row to the EF change tracker; it does NOT call
/// SaveChangesAsync. Call SaveChangesAsync on the module's own session after Enqueue to
/// commit both the domain mutation and the notification intent in one transaction.
/// </remarks>
public interface INotificationOutboxWriter
{
    void Enqueue(
        string notificationType,
        string recipientEmail,
        string aggregateType,
        Guid aggregateId,
        string payloadJson,
        DateTimeOffset now);
}
