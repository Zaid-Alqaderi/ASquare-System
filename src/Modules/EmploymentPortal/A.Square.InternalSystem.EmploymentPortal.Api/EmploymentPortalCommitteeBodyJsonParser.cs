using System.Text.Json;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.Organization.Application;

namespace A.Square.InternalSystem.EmploymentPortal.Api;

/// <summary>Strict shape parsing for D-042 committee routes; semantic rules live in Organization.</summary>
internal static class EmploymentPortalCommitteeBodyJsonParser
{
    public static bool TryParseCreate(JsonElement root, out CommitteeCreateCommand? command, out string error)
    {
        command = null;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.CommitteeCreateBody,
                "committee create body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "code", seen, out var code, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "displayName", seen, out var displayName, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseOptionalString(root, "description", seen, out var description, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseStringArray(
                root,
                "permissionCodes",
                seen,
                required: false,
                out var permissionCodes,
                out error))
        {
            return false;
        }

        command = new CommitteeCreateCommand(code!, displayName!, description, permissionCodes);
        return true;
    }

    public static bool TryParseUpdate(JsonElement root, out CommitteeUpdateCommand? command, out string error)
    {
        command = null;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.CommitteeUpdateBody,
                "committee update body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRowVersion(root, seen, out var rowVersion, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "displayName", seen, out var displayName, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseOptionalString(root, "description", seen, out var description, out error))
        {
            return false;
        }

        command = new CommitteeUpdateCommand(rowVersion, displayName!, description);
        return true;
    }

    public static bool TryParseRowVersionOnly(JsonElement root, out Guid rowVersion, out string error)
    {
        rowVersion = Guid.Empty;
        return EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                   root,
                   EmploymentPortalJsonPropertyAllowlists.CommitteeRowVersionBody,
                   "committee body",
                   out var seen,
                   out error)
               && EmploymentPortalJsonStrictObjectParser.TryParseRowVersion(root, seen, out rowVersion, out error);
    }

    public static bool TryParsePermissions(JsonElement root, out CommitteePermissionsCommand? command, out string error)
    {
        command = null;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.CommitteePermissionsBody,
                "committee permissions body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRowVersion(root, seen, out var rowVersion, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseStringArray(
                root,
                "permissionCodes",
                seen,
                required: true,
                out var permissionCodes,
                out error))
        {
            return false;
        }

        command = new CommitteePermissionsCommand(rowVersion, permissionCodes);
        return true;
    }

    public static bool TryParseMemberAdd(JsonElement root, out Guid employeeId, out string reason, out string error)
    {
        employeeId = Guid.Empty;
        reason = string.Empty;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.CommitteeMemberAddBody,
                "committee member body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredGuid(root, "employeeId", seen, out employeeId, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "reason", seen, out var rawReason, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeReason(rawReason, out reason, out error))
        {
            return false;
        }

        return true;
    }

    public static bool TryParseMemberRevoke(JsonElement root, out string reason, out string error)
    {
        reason = string.Empty;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.CommitteeMemberRevokeBody,
                "committee member revoke body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "reason", seen, out var rawReason, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeReason(rawReason, out reason, out error))
        {
            return false;
        }

        return true;
    }
}
