using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.Website.Submissions.Domain;

namespace A.Square.InternalSystem.Persistence;

internal static class SharedAuditSubmissionsSnapshotValidator
{
    private static readonly HashSet<string> SnapshotKeys = new(StringComparer.Ordinal)
    {
        SubmissionsAuditCodes.SnapshotBusinessStatusKey,
    };

    public static void Validate(SharedAuditEventAppendRequest request)
    {
        var allowedStatuses = request.ActionCode switch
        {
            SubmissionsAuditCodes.CareerApplicationStatusChanged when
                request.ResourceType == SubmissionsAuditCodes.ResourceTypeCareerApplication =>
                CareerApplicationBusinessStatuses.All,
            SubmissionsAuditCodes.ServiceRequestStatusChanged when
                request.ResourceType == SubmissionsAuditCodes.ResourceTypeServiceRequest =>
                ServiceRequestBusinessStatuses.All,
            SubmissionsAuditCodes.MeetingBookingStatusChanged when
                request.ResourceType == SubmissionsAuditCodes.ResourceTypeMeetingBooking =>
                MeetingBookingBusinessStatuses.All,
            _ => throw new ArgumentException(
                $"Unsupported Submissions audit action '{request.ActionCode}' for resource type '{request.ResourceType}'."),
        };

        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Succeeded, StringComparison.Ordinal))
        {
            throw new ArgumentException("Submissions audit events must use the Succeeded outcome.");
        }

        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException("Submissions audit events require a resource id.");
        }

        if (request.SnapshotSchemaVersion != SubmissionsAuditCodes.SnapshotSchemaVersion)
        {
            throw new ArgumentException("Submissions audit events must use snapshot schema version 1.");
        }

        ValidateSnapshot(request.BeforeSnapshot, allowedStatuses, "Before");
        ValidateSnapshot(request.AfterSnapshot, allowedStatuses, "After");
    }

    private static void ValidateSnapshot(JsonDocument? snapshot, IReadOnlyList<string> allowedStatuses, string label)
    {
        if (snapshot is null)
        {
            throw new ArgumentException($"{label} snapshot is required for Submissions status changes.");
        }

        SharedAuditJsonPrimitives.EnsureExactObjectKeys(snapshot.RootElement, SnapshotKeys, $"{label} snapshot");
        var status = snapshot.RootElement.GetProperty(SubmissionsAuditCodes.SnapshotBusinessStatusKey);
        if (status.ValueKind != JsonValueKind.String || !allowedStatuses.Contains(status.GetString()!, StringComparer.Ordinal))
        {
            throw new ArgumentException($"{label} snapshot business_status is not a known status.");
        }
    }
}
