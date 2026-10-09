using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Careers.Application;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Leave.Application;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.Notes.Application;
using A.Square.InternalSystem.Organization.Application;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.Projects.Application;
using A.Square.InternalSystem.Reports.Application;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.TaskManagement.Application;
using A.Square.InternalSystem.VendorDirectory.Application;
using A.Square.InternalSystem.Website.Submissions.Domain;

namespace A.Square.InternalSystem.Persistence;

public sealed class SharedAuditEventWriter(InternalSystemDbContext database) : ISharedAuditEventWriter
{
    public Task AppendAsync(SharedAuditEventAppendRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        ValidateGenericInvariants(request);

        if (string.Equals(request.ModuleCode, ProfilesAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditProfilesSnapshotValidator.Validate(request);
        }
        else if (string.Equals(request.ModuleCode, CalendarAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditCalendarSnapshotValidator.Validate(request);
        }
        else if (string.Equals(request.ModuleCode, CareerOpportunityAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditCareersSnapshotValidator.Validate(request);
        }
        else if (string.Equals(request.ModuleCode, MeetingDetailsAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditMeetingDetailsSnapshotValidator.Validate(request);
        }
        else if (string.Equals(request.ModuleCode, VendorDirectoryAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditVendorDirectorySnapshotValidator.Validate(request);
        }
        else if (string.Equals(request.ModuleCode, TaskManagementAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditTaskManagementSnapshotValidator.Validate(request);
        }
        else if (string.Equals(request.ModuleCode, FilesRepositoryAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditFilesRepositorySnapshotValidator.Validate(request);
        }
        else if (string.Equals(request.ModuleCode, EmploymentPortalAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditEmploymentPortalSnapshotValidator.Validate(request);
        }
        else if (string.Equals(request.ModuleCode, IdentityAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditIdentitySnapshotValidator.Validate(request);
        }
        else if (string.Equals(request.ModuleCode, SubmissionsAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditSubmissionsSnapshotValidator.Validate(request);
        }
        else if (string.Equals(request.ModuleCode, ProjectsAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditProjectsSnapshotValidator.Validate(request);
        }
        else if (string.Equals(request.ModuleCode, OrganizationAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditOrganizationSnapshotValidator.Validate(request);
        }
        else if (string.Equals(request.ModuleCode, ReportsAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditReportsNotesValidator.ValidateReports(request);
        }
        else if (string.Equals(request.ModuleCode, NotesAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditReportsNotesValidator.ValidateNotes(request);
        }
        else if (string.Equals(request.ModuleCode, LeaveAuditCodes.ModuleCode, StringComparison.Ordinal))
        {
            SharedAuditLeaveSnapshotValidator.Validate(request);
        }
        else
        {
            throw new ArgumentException(
                $"Unsupported Shared Audit module code '{request.ModuleCode}'.",
                nameof(request));
        }

        var auditEvent = new SharedAuditEvent(
            Guid.NewGuid(),
            request.OccurredAt,
            request.CorrelationId,
            request.ActorKind.ToString(),
            request.ActorEmployeeId,
            request.ActorSubjectId,
            request.ModuleCode,
            request.ActionCode,
            request.ResourceType,
            request.ResourceId,
            request.Outcome,
            SerializeSnapshot(request.BeforeSnapshot),
            SerializeSnapshot(request.AfterSnapshot),
            request.SnapshotSchemaVersion);

        database.SharedAuditEvents.Add(auditEvent);
        return Task.CompletedTask;
    }

    private static void ValidateGenericInvariants(SharedAuditEventAppendRequest request)
    {
        if (request.ActorKind == SharedAuditActorKind.Employee)
        {
            if (request.ActorEmployeeId is null || request.ActorEmployeeId == Guid.Empty || request.ActorSubjectId is not null)
            {
                throw new ArgumentException("An audit actor is required.", nameof(request));
            }
        }
        else if (request.ActorEmployeeId is not null || request.ActorSubjectId is null || request.ActorSubjectId == Guid.Empty)
        {
            throw new ArgumentException("A worker or machine-client actor needs a subject id and no employee.", nameof(request));
        }

        if (request.CorrelationId == Guid.Empty)
        {
            throw new ArgumentException("A correlation identifier is required.", nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.ModuleCode) ||
            string.IsNullOrWhiteSpace(request.ActionCode) ||
            string.IsNullOrWhiteSpace(request.ResourceType))
        {
            throw new ArgumentException("Module, action and resource type codes are required.", nameof(request));
        }

        if (request.Outcome is not (SharedAuditOutcomes.Succeeded or SharedAuditOutcomes.Denied))
        {
            throw new ArgumentException("Outcome must be Succeeded or Denied.", nameof(request));
        }

        EnsureJsonObjectOrNull(request.BeforeSnapshot, nameof(request.BeforeSnapshot));
        EnsureJsonObjectOrNull(request.AfterSnapshot, nameof(request.AfterSnapshot));

        var hasSnapshot = request.BeforeSnapshot is not null || request.AfterSnapshot is not null;
        if (!hasSnapshot)
        {
            if (request.SnapshotSchemaVersion is not null)
            {
                throw new ArgumentException(
                    "Snapshot schema version must be null when both snapshots are null.",
                    nameof(request));
            }

            return;
        }

        if (request.SnapshotSchemaVersion is null || request.SnapshotSchemaVersion < 1)
        {
            throw new ArgumentException(
                "Snapshot schema version must be present and at least 1 when a snapshot is provided.",
                nameof(request));
        }
    }

    private static void EnsureJsonObjectOrNull(JsonDocument? snapshot, string parameterName)
    {
        if (snapshot is null)
        {
            return;
        }

        if (snapshot.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Audit snapshots must be JSON objects when present.", parameterName);
        }
    }

    private static string? SerializeSnapshot(JsonDocument? snapshot) =>
        snapshot?.RootElement.GetRawText();
}
