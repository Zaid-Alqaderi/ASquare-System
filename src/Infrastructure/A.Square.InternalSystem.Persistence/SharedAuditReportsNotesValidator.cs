using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Notes.Application;
using A.Square.InternalSystem.Reports.Application;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

internal static class SharedAuditReportsNotesValidator
{
    public static void ValidateReports(SharedAuditEventAppendRequest request) => Validate(request, ReportsAuditCodes.ResourceType, ReportsAuditCodes.Actions);
    public static void ValidateNotes(SharedAuditEventAppendRequest request) => Validate(request, NotesAuditCodes.ResourceType, NotesAuditCodes.Actions);
    private static void Validate(SharedAuditEventAppendRequest request, string resourceType, IReadOnlySet<string> actions)
    {
        if (request.Outcome != SharedAuditOutcomes.Succeeded || !actions.Contains(request.ActionCode) || request.ResourceType != resourceType || request.ResourceId is null)
            throw new ArgumentException("The Reports/Notes audit event is invalid.", nameof(request));
        if (request.BeforeSnapshot is not null || request.AfterSnapshot is not null || request.SnapshotSchemaVersion is not null)
            throw new ArgumentException("Reports and Notes audit events must not contain private content snapshots.", nameof(request));
    }
}
