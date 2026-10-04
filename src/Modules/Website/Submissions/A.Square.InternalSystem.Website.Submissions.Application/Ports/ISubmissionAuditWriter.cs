namespace A.Square.InternalSystem.Website.Submissions.Application.Ports;

public sealed record SubmissionStatusChangedAudit(
    string ActionCode,
    string ResourceType,
    Guid ResourceId,
    Guid ActorEmployeeId,
    Guid CorrelationId,
    string PreviousStatus,
    string NewStatus,
    DateTimeOffset OccurredAt);

/// <summary>
/// Records reviewer actions in Shared Audit. Like every module's audit path (D-016) it is implemented in central
/// Persistence; the append is staged on the caller's unit of work so it commits with the change it records.
/// </summary>
public interface ISubmissionAuditWriter
{
    Task RecordStatusChangedAsync(SubmissionStatusChangedAudit audit, CancellationToken cancellationToken);
}
