using System.Text.Json;
using A.Square.InternalSystem.EmploymentPortal.Application;

namespace A.Square.InternalSystem.EmploymentPortal.Api;

internal static class EmploymentPortalBodyJsonParser
{
    public static bool TryParseCreate(JsonElement root, out EmploymentPortalCreateDocument? document, out string error)
    {
        document = null;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.CreateBody,
                "create body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "employeeNumber", seen, out var employeeNumber, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "displayName", seen, out var displayName, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "workEmail", seen, out var workEmail, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredDateTimeOffset(root, "hiredAt", seen, out var hiredAt, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "jobTitle", seen, out var jobTitle, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseOptionalGuid(root, "departmentId", seen, out var departmentId, out error)
            || !TryParseRoleAssignments(root, "initialRoleAssignments", seen, required: true, out var roles, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "reason", seen, out var reason, out error))
        {
            return false;
        }

        if (!EmploymentPortalFieldNormalization.TryNormalizeRequired(
                employeeNumber,
                EmploymentPortalFieldNormalization.EmployeeNumberMaxScalars,
                "employee number",
                out var normalizedNumber,
                out error)
            || !EmploymentPortalFieldNormalization.TryNormalizeRequired(
                displayName,
                EmploymentPortalFieldNormalization.DisplayNameMaxScalars,
                "display name",
                out var normalizedName,
                out error)
            || !EmploymentPortalFieldNormalization.TryNormalizeWorkEmail(workEmail, out var normalizedEmail, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeJobTitle(jobTitle, out var normalizedTitle, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeReason(reason, out var normalizedReason, out error)
            || !EmploymentPortalAggregateValidation.TryValidateRolePlan(
                roles,
                departmentId,
                allowCeoRole: false,
                out var normalizedRoles,
                out error))
        {
            return false;
        }

        document = new EmploymentPortalCreateDocument(
            normalizedNumber,
            normalizedName,
            normalizedEmail,
            hiredAt,
            normalizedTitle,
            departmentId,
            normalizedRoles,
            normalizedReason);
        return true;
    }

    public static bool TryParsePatch(JsonElement root, out EmploymentPortalPatchDocument? document, out string error)
    {
        document = null;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.PatchBody,
                "patch body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRowVersion(root, seen, out var rowVersion, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseOptionalString(root, "displayName", seen, out var displayName, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseOptionalString(root, "workEmail", seen, out var workEmail, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "reason", seen, out var reason, out error))
        {
            return false;
        }

        if (!seen.Contains("displayName") && !seen.Contains("workEmail"))
        {
            error = "At least one of displayName or workEmail must be supplied.";
            return false;
        }

        string? normalizedName = null;
        string? normalizedEmail = null;
        if (seen.Contains("displayName"))
        {
            if (displayName is null)
            {
                error = "displayName must be a string.";
                return false;
            }

            if (!EmploymentPortalFieldNormalization.TryNormalizeRequired(
                    displayName,
                    EmploymentPortalFieldNormalization.DisplayNameMaxScalars,
                    "display name",
                    out normalizedName,
                    out error))
            {
                return false;
            }
        }

        if (seen.Contains("workEmail"))
        {
            if (workEmail is null)
            {
                error = "workEmail must be a string.";
                return false;
            }

            if (!EmploymentPortalFieldNormalization.TryNormalizeWorkEmail(workEmail, out normalizedEmail, out error))
            {
                return false;
            }
        }

        if (!EmploymentPortalAggregateValidation.TryNormalizeReason(reason, out var normalizedReason, out error))
        {
            return false;
        }

        document = new EmploymentPortalPatchDocument(rowVersion, normalizedName, normalizedEmail, normalizedReason);
        return true;
    }

    public static bool TryParseLifecycle(JsonElement root, out EmploymentPortalLifecycleDocument? document, out string error)
    {
        document = null;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.LifecycleBody,
                "lifecycle body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRowVersion(root, seen, out var rowVersion, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "reason", seen, out var reason, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeReason(reason, out var normalizedReason, out error))
        {
            return false;
        }

        document = new EmploymentPortalLifecycleDocument(rowVersion, normalizedReason);
        return true;
    }

    public static bool TryParseReactivate(JsonElement root, out EmploymentPortalReactivateDocument? document, out string error)
    {
        document = null;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.ReactivateBody,
                "reactivate body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRowVersion(root, seen, out var rowVersion, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "jobTitle", seen, out var jobTitle, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseOptionalGuid(root, "departmentId", seen, out var departmentId, out error)
            || !TryParseRoleAssignments(root, "roleAssignments", seen, required: true, out var roles, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "reason", seen, out var reason, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeJobTitle(jobTitle, out var normalizedTitle, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeReason(reason, out var normalizedReason, out error)
            || !EmploymentPortalAggregateValidation.TryValidateRolePlan(
                roles,
                departmentId,
                allowCeoRole: false,
                out var normalizedRoles,
                out error))
        {
            return false;
        }

        document = new EmploymentPortalReactivateDocument(
            rowVersion,
            normalizedTitle,
            departmentId,
            normalizedRoles,
            normalizedReason);
        return true;
    }

    public static bool TryParsePromote(JsonElement root, out EmploymentPortalPromoteDocument? document, out string error)
    {
        document = null;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.PromoteBody,
                "promote body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRowVersion(root, seen, out var rowVersion, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "jobTitle", seen, out var jobTitle, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "reason", seen, out var reason, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeJobTitle(jobTitle, out var normalizedTitle, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeReason(reason, out var normalizedReason, out error))
        {
            return false;
        }

        document = new EmploymentPortalPromoteDocument(rowVersion, normalizedTitle, normalizedReason);
        return true;
    }

    public static bool TryParseTransfer(JsonElement root, out EmploymentPortalTransferDocument? document, out string error)
    {
        document = null;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.TransferBody,
                "transfer body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRowVersion(root, seen, out var rowVersion, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredGuid(root, "departmentId", seen, out var departmentId, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "reason", seen, out var reason, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeReason(reason, out var normalizedReason, out error))
        {
            return false;
        }

        document = new EmploymentPortalTransferDocument(rowVersion, departmentId, normalizedReason);
        return true;
    }

    public static bool TryParseAssignRole(JsonElement root, out EmploymentPortalAssignRoleDocument? document, out string error)
    {
        document = null;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.AssignRoleBody,
                "assign role body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRowVersion(root, seen, out var rowVersion, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "roleCode", seen, out var roleCode, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseOptionalGuid(root, "scopeDepartmentId", seen, out var scope, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseOptionalGuid(root, "departmentId", seen, out var departmentId, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "reason", seen, out var reason, out error)
            || !EmploymentPortalFieldNormalization.TryNormalizeRoleCode(roleCode, out var normalizedRole, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeReason(reason, out var normalizedReason, out error))
        {
            return false;
        }

        document = new EmploymentPortalAssignRoleDocument(
            rowVersion,
            normalizedRole,
            scope,
            departmentId,
            normalizedReason);
        return true;
    }

    public static bool TryParseCommitteeAssign(
        JsonElement root,
        out EmploymentPortalCommitteeAssignDocument? document,
        out string error)
    {
        document = null;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.CommitteeAssignBody,
                "committee assign body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRowVersion(root, seen, out var rowVersion, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredGuid(
                root,
                "organizationalGroupId",
                seen,
                out var groupId,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "reason", seen, out var reason, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeReason(reason, out var normalizedReason, out error))
        {
            return false;
        }

        document = new EmploymentPortalCommitteeAssignDocument(rowVersion, groupId, normalizedReason);
        return true;
    }

    public static bool TryParseCeoHandover(
        JsonElement root,
        out EmploymentPortalCeoHandoverDocument? document,
        out string error)
    {
        document = null;
        if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                root,
                EmploymentPortalJsonPropertyAllowlists.CeoHandoverBody,
                "ceo handover body",
                out var seen,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredGuid(
                root,
                "incomingEmployeeId",
                seen,
                out var incomingEmployeeId,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredGuid(
                root,
                "outgoingRowVersion",
                seen,
                out var outgoingRowVersion,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredGuid(
                root,
                "incomingRowVersion",
                seen,
                out var incomingRowVersion,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(
                root,
                "outgoingJobTitle",
                seen,
                out var outgoingJobTitle,
                out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseOptionalGuid(
                root,
                "outgoingDepartmentId",
                seen,
                out var outgoingDepartmentId,
                out error)
            || !TryParseRoleAssignments(root, "outgoingRoleAssignments", seen, required: true, out var roles, out error)
            || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(root, "reason", seen, out var reason, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeJobTitle(outgoingJobTitle, out var normalizedTitle, out error)
            || !EmploymentPortalAggregateValidation.TryNormalizeReason(reason, out var normalizedReason, out error)
            || !EmploymentPortalAggregateValidation.TryValidateRolePlan(
                roles,
                outgoingDepartmentId,
                allowCeoRole: false,
                out var normalizedRoles,
                out error))
        {
            return false;
        }

        document = new EmploymentPortalCeoHandoverDocument(
            incomingEmployeeId,
            outgoingRowVersion,
            incomingRowVersion,
            normalizedTitle,
            outgoingDepartmentId,
            normalizedRoles,
            normalizedReason);
        return true;
    }

    private static bool TryParseRoleAssignments(
        JsonElement root,
        string fieldName,
        HashSet<string> seen,
        bool required,
        out IReadOnlyList<EmploymentPortalRoleAssignmentInput> roles,
        out string error)
    {
        roles = Array.Empty<EmploymentPortalRoleAssignmentInput>();
        error = string.Empty;
        if (!seen.Contains(fieldName))
        {
            if (required)
            {
                error = $"{fieldName} is required.";
                return false;
            }

            return true;
        }

        var element = root.GetProperty(fieldName);
        if (element.ValueKind != JsonValueKind.Array)
        {
            error = $"{fieldName} must be an array.";
            return false;
        }

        var list = new List<EmploymentPortalRoleAssignmentInput>();
        foreach (var item in element.EnumerateArray())
        {
            if (!EmploymentPortalJsonStrictObjectParser.TryValidateObject(
                    item,
                    EmploymentPortalJsonPropertyAllowlists.RoleAssignment,
                    "role assignment",
                    out var itemSeen,
                    out error)
                || !EmploymentPortalJsonStrictObjectParser.TryParseRequiredString(
                    item,
                    "roleCode",
                    itemSeen,
                    out var roleCode,
                    out error)
                || !EmploymentPortalJsonStrictObjectParser.TryParseOptionalGuid(
                    item,
                    "scopeDepartmentId",
                    itemSeen,
                    out var scope,
                    out error)
                || !EmploymentPortalFieldNormalization.TryNormalizeRoleCode(roleCode, out var normalizedRole, out error))
            {
                return false;
            }

            list.Add(new EmploymentPortalRoleAssignmentInput(normalizedRole, scope));
        }

        roles = list;
        return true;
    }
}
