using System.Text.Json;
using A.Square.InternalSystem.TaskManagement.Application;

namespace A.Square.InternalSystem.TaskManagement.Api;

internal static class TaskManagementBodyJsonParser
{
    public static bool TryParseCreate(JsonElement root, out TaskCreateDocument? document, out string error)
    {
        document = null;
        if (!TaskManagementJsonStrictObjectParser.TryValidateObject(
                root,
                TaskManagementJsonPropertyAllowlists.Create,
                "create body",
                out var seen,
                out error))
        {
            return false;
        }

        if (!TaskManagementJsonStrictObjectParser.TryParseRequiredString(root, "title", seen, out var title, out error) ||
            !TaskManagementJsonStrictObjectParser.TryParseOptionalString(root, "description", seen, out var description, out error) ||
            !TaskManagementJsonStrictObjectParser.TryParseRequiredString(root, "priority", seen, out var priority, out error) ||
            !TaskManagementJsonStrictObjectParser.TryParseRequiredInstant(root, "deadlineAt", seen, out var deadlineAt, out error) ||
            !TaskManagementJsonStrictObjectParser.TryParseRequiredString(root, "timeZoneId", seen, out var timeZoneId, out error) ||
            !TryParseAssigneeIds(root, seen, out var assigneeIds, out error) ||
            !TaskManagementJsonStrictObjectParser.TryParseOptionalGuid(root, "projectId", seen, out var projectId, out error) ||
            !TaskManagementJsonStrictObjectParser.TryParseOptionalGuid(root, "columnId", seen, out var columnId, out error) ||
            !TaskManagementJsonStrictObjectParser.TryParseOptionalNumber(root, "position", seen, out var position, out error))
        {
            return false;
        }

        if (!TaskManagementFieldNormalization.TryNormalizeTitle(title, out var normalizedTitle, out error) ||
            !TaskManagementFieldNormalization.TryNormalizeOptionalDescription(description, out var normalizedDescription, out error) ||
            !TaskManagementFieldNormalization.TryNormalizePriority(priority, out var normalizedPriority, out error) ||
            !TaskManagementFieldNormalization.TryNormalizeIanaTimeZoneId(timeZoneId, out var normalizedTimeZoneId, out error))
        {
            return false;
        }

        if ((projectId is null) != (columnId is null))
        {
            error = "projectId and columnId must be set together, or not at all.";
            return false;
        }

        document = new TaskCreateDocument(
            normalizedTitle,
            normalizedDescription,
            normalizedPriority,
            deadlineAt,
            normalizedTimeZoneId,
            assigneeIds,
            projectId,
            columnId,
            position);
        return true;
    }

    public static bool TryParseUpdate(JsonElement root, out TaskUpdateDocument? document, out string error)
    {
        document = null;
        if (!TaskManagementJsonStrictObjectParser.TryValidateObject(
                root,
                TaskManagementJsonPropertyAllowlists.Update,
                "update body",
                out var seen,
                out error))
        {
            return false;
        }

        if (!TaskManagementJsonStrictObjectParser.TryParseRowVersion(root, seen, out var rowVersion, out error) ||
            !TaskManagementJsonStrictObjectParser.TryParseRequiredString(root, "title", seen, out var title, out error) ||
            !TaskManagementJsonStrictObjectParser.TryParseOptionalString(root, "description", seen, out var description, out error) ||
            !TaskManagementJsonStrictObjectParser.TryParseRequiredString(root, "priority", seen, out var priority, out error) ||
            !TaskManagementJsonStrictObjectParser.TryParseRequiredInstant(root, "deadlineAt", seen, out var deadlineAt, out error) ||
            !TaskManagementJsonStrictObjectParser.TryParseRequiredString(root, "timeZoneId", seen, out var timeZoneId, out error))
        {
            return false;
        }

        if (!TaskManagementFieldNormalization.TryNormalizeTitle(title, out var normalizedTitle, out error) ||
            !TaskManagementFieldNormalization.TryNormalizeOptionalDescription(description, out var normalizedDescription, out error) ||
            !TaskManagementFieldNormalization.TryNormalizePriority(priority, out var normalizedPriority, out error) ||
            !TaskManagementFieldNormalization.TryNormalizeIanaTimeZoneId(timeZoneId, out var normalizedTimeZoneId, out error))
        {
            return false;
        }

        document = new TaskUpdateDocument(
            rowVersion,
            normalizedTitle,
            normalizedDescription,
            normalizedPriority,
            deadlineAt,
            normalizedTimeZoneId);
        return true;
    }

    public static bool TryParseRowVersionOnly(JsonElement root, out Guid rowVersion, out string error)
    {
        rowVersion = Guid.Empty;
        if (!TaskManagementJsonStrictObjectParser.TryValidateObject(
                root,
                TaskManagementJsonPropertyAllowlists.RowVersionOnly,
                "body",
                out var seen,
                out error))
        {
            return false;
        }

        return TaskManagementJsonStrictObjectParser.TryParseRowVersion(root, seen, out rowVersion, out error);
    }

    public static bool TryParseReject(
        JsonElement root,
        out Guid rowVersion,
        out string reason,
        out string error)
    {
        rowVersion = Guid.Empty;
        reason = string.Empty;
        if (!TaskManagementJsonStrictObjectParser.TryValidateObject(
                root,
                TaskManagementJsonPropertyAllowlists.Reject,
                "reject body",
                out var seen,
                out error))
        {
            return false;
        }

        if (!TaskManagementJsonStrictObjectParser.TryParseRowVersion(root, seen, out rowVersion, out error) ||
            !TaskManagementJsonStrictObjectParser.TryParseRequiredString(root, "reason", seen, out var rawReason, out error) ||
            !TaskManagementFieldNormalization.TryNormalizeRejectionReason(rawReason, out reason, out error))
        {
            return false;
        }

        return true;
    }

    public static bool TryParseReplace(
        JsonElement root,
        out Guid rowVersion,
        out Guid newAssigneeEmployeeId,
        out string error)
    {
        rowVersion = Guid.Empty;
        newAssigneeEmployeeId = Guid.Empty;
        if (!TaskManagementJsonStrictObjectParser.TryValidateObject(
                root,
                TaskManagementJsonPropertyAllowlists.Replace,
                "replace body",
                out var seen,
                out error))
        {
            return false;
        }

        return TaskManagementJsonStrictObjectParser.TryParseRowVersion(root, seen, out rowVersion, out error) &&
               TaskManagementJsonStrictObjectParser.TryParseRequiredGuid(
                   root,
                   "newAssigneeEmployeeId",
                   seen,
                   out newAssigneeEmployeeId,
                   out error);
    }

    private static bool TryParseAssigneeIds(
        JsonElement root,
        HashSet<string> seen,
        out Guid[] assigneeIds,
        out string error)
    {
        assigneeIds = [];
        error = string.Empty;
        if (!seen.Contains("assigneeEmployeeIds"))
        {
            error = "assigneeEmployeeIds is required.";
            return false;
        }

        var element = root.GetProperty("assigneeEmployeeIds");
        if (element.ValueKind != JsonValueKind.Array)
        {
            error = "assigneeEmployeeIds must be an array.";
            return false;
        }

        var ids = new List<Guid>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
            {
                error = "assigneeEmployeeIds entries must be UUID strings.";
                return false;
            }

            var raw = item.GetString();
            if (string.IsNullOrEmpty(raw) || !Guid.TryParse(raw, out var id) || id == Guid.Empty)
            {
                error = "assigneeEmployeeIds entries must be nonempty UUIDs.";
                return false;
            }

            ids.Add(id);
        }

        if (ids.Count == 0 || ids.Distinct().Count() != ids.Count)
        {
            error = "At least one distinct active assignee is required.";
            return false;
        }

        assigneeIds = ids.ToArray();
        return true;
    }
}
