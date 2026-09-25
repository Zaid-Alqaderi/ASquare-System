using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.Website.Submissions.Application.Ports;
using A.Square.InternalSystem.Website.Submissions.Domain;

namespace A.Square.InternalSystem.Persistence;

/// <summary>Submissions reviewer events go to <c>shared_audit_events</c> through <see cref="ISharedAuditEventWriter"/>.</summary>
public sealed class DatabaseSubmissionAuditWriter(ISharedAuditEventWriter sharedAudit) : ISubmissionAuditWriter
{
    public Task RecordStatusChangedAsync(SubmissionStatusChangedAudit audit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(audit);

        return sharedAudit.AppendAsync(
            new SharedAuditEventAppendRequest(
                audit.CorrelationId,
                audit.ActorEmployeeId,
                SubmissionsAuditCodes.ModuleCode,
                audit.ActionCode,
                audit.ResourceType,
                audit.ResourceId,
                SharedAuditOutcomes.Succeeded,
                StatusSnapshot(audit.PreviousStatus),
                StatusSnapshot(audit.NewStatus),
                SubmissionsAuditCodes.SnapshotSchemaVersion,
                audit.OccurredAt),
            cancellationToken);
    }

    private static JsonDocument StatusSnapshot(string status) =>
        JsonSerializer.SerializeToDocument(
            new Dictionary<string, string> { [SubmissionsAuditCodes.SnapshotBusinessStatusKey] = status });
}
