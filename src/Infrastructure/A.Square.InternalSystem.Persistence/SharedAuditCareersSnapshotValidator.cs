using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Careers.Application;
using A.Square.InternalSystem.Careers.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

internal static class SharedAuditCareersSnapshotValidator
{
    private static readonly HashSet<string> PublishedKeys = new(StringComparer.Ordinal)
    {
        "id",
        "department_id",
        "status",
        "display_order",
        "skill_count",
        "has_deadline",
    };

    private static readonly HashSet<string> StatusCodes =
        new(CareerOpportunityStatuses.All, StringComparer.Ordinal);

    public static void Validate(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.ResourceType, CareerOpportunityAuditCodes.ResourceType, StringComparison.Ordinal))
        {
            throw new ArgumentException("Careers audit events must use the CareerOpportunity resource type.", nameof(request));
        }

        switch (request.ActionCode)
        {
            case CareerOpportunityAuditCodes.CareerOpportunityPublished:
                ValidatePublished(request);
                break;
            case CareerOpportunityAuditCodes.CareerOpportunityCreateDenied:
                ValidateDenied(request);
                break;
            default:
                throw new ArgumentException($"Unsupported Careers audit action '{request.ActionCode}'.", nameof(request));
        }
    }

    private static void ValidatePublished(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Succeeded, StringComparison.Ordinal) ||
            request.ResourceId is null || request.ResourceId == Guid.Empty ||
            request.BeforeSnapshot is not null ||
            request.AfterSnapshot is null ||
            request.SnapshotSchemaVersion != CareerOpportunityAuditCodes.SnapshotSchemaVersion)
        {
            throw new ArgumentException(
                "CareerOpportunityPublished requires a resource id, Succeeded outcome, and a version-1 after snapshot only.",
                nameof(request));
        }

        var snapshot = request.AfterSnapshot.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(snapshot, PublishedKeys, "career opportunity published after-snapshot");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(snapshot, "id", "career opportunity published after-snapshot"),
            "career opportunity published after-snapshot.id");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(snapshot, "department_id", "career opportunity published after-snapshot"),
            "career opportunity published after-snapshot.department_id");
        SharedAuditJsonPrimitives.EnsureStringAllowlist(
            SharedAuditJsonPrimitives.RequireProperty(snapshot, "status", "career opportunity published after-snapshot"),
            "career opportunity published after-snapshot.status",
            StatusCodes);
        SharedAuditJsonPrimitives.EnsureNonNegativeIntInRange(
            SharedAuditJsonPrimitives.RequireProperty(snapshot, "display_order", "career opportunity published after-snapshot"),
            "career opportunity published after-snapshot.display_order",
            int.MaxValue);
        SharedAuditJsonPrimitives.EnsureNonNegativeIntInRange(
            SharedAuditJsonPrimitives.RequireProperty(snapshot, "skill_count", "career opportunity published after-snapshot"),
            "career opportunity published after-snapshot.skill_count",
            50);
        SharedAuditJsonPrimitives.EnsureBoolean(
            SharedAuditJsonPrimitives.RequireProperty(snapshot, "has_deadline", "career opportunity published after-snapshot"),
            "career opportunity published after-snapshot.has_deadline");
    }

    private static void ValidateDenied(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Denied, StringComparison.Ordinal) ||
            request.ResourceId is not null ||
            request.BeforeSnapshot is not null ||
            request.AfterSnapshot is not null ||
            request.SnapshotSchemaVersion is not null)
        {
            throw new ArgumentException(
                "CareerOpportunityCreateDenied requires Denied outcome and no resource id or snapshots.",
                nameof(request));
        }
    }
}
