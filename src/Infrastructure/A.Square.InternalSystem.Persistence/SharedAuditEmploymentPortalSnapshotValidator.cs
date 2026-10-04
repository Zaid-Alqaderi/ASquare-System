using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

internal static class SharedAuditEmploymentPortalSnapshotValidator
{
    public static void Validate(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(
                request.ActionCode,
                EmploymentPortalAuditCodes.EmploymentPortalAccessDenied,
                StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Unsupported Employment Portal audit action '{request.ActionCode}'.",
                nameof(request));
        }

        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Denied, StringComparison.Ordinal))
        {
            throw new ArgumentException("Employment Portal audits must use Denied outcome.", nameof(request));
        }

        if (request.ResourceType is not (
            EmploymentPortalAuditCodes.ResourceTypeEmployee or EmploymentPortalAuditCodes.ResourceTypePortal))
        {
            throw new ArgumentException(
                "Employment Portal audits must use Employee or EmploymentPortal resource types.",
                nameof(request));
        }

        if (string.Equals(request.ResourceType, EmploymentPortalAuditCodes.ResourceTypeEmployee, StringComparison.Ordinal)
            && (request.ResourceId is null || request.ResourceId == Guid.Empty))
        {
            throw new ArgumentException(
                "Employment Portal Employee denials require a resource id.",
                nameof(request));
        }

        if (string.Equals(request.ResourceType, EmploymentPortalAuditCodes.ResourceTypePortal, StringComparison.Ordinal)
            && request.ResourceId is not null)
        {
            throw new ArgumentException(
                "Employment Portal portal denials must use a null resource id.",
                nameof(request));
        }

        if (request.BeforeSnapshot is not null || request.AfterSnapshot is not null || request.SnapshotSchemaVersion is not null)
        {
            throw new ArgumentException("Employment Portal denials must not include snapshots.", nameof(request));
        }
    }
}
