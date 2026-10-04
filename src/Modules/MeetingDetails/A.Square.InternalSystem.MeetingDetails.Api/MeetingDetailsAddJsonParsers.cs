using System.Text.Json;
using A.Square.InternalSystem.MeetingDetails.Application;

namespace A.Square.InternalSystem.MeetingDetails.Api;

/// <summary>Parses the single-item "add" request bodies for each meeting-details child kind.</summary>
internal static class MeetingDetailsAddJsonParsers
{
    public static bool TryParseNote(
        JsonElement root,
        out MeetingDetailsAddNoteDocument? document,
        out string error)
    {
        document = null;
        if (!TryValidateBody(root, MeetingDetailsJsonPropertyAllowlists.NoteBody, out var seen, out error))
        {
            return false;
        }

        if (!TryRequireString(root, seen, "content", out var content, out error))
        {
            return false;
        }

        document = new MeetingDetailsAddNoteDocument(content);
        return true;
    }

    public static bool TryParseDiscussionPoint(
        JsonElement root,
        out MeetingDetailsAddDiscussionPointDocument? document,
        out string error)
    {
        document = null;
        if (!TryValidateBody(root, MeetingDetailsJsonPropertyAllowlists.DiscussionPointBody, out var seen, out error))
        {
            return false;
        }

        if (!TryRequireString(root, seen, "content", out var content, out error))
        {
            return false;
        }

        document = new MeetingDetailsAddDiscussionPointDocument(content);
        return true;
    }

    public static bool TryParseDecision(
        JsonElement root,
        out MeetingDetailsAddDecisionDocument? document,
        out string error)
    {
        document = null;
        if (!TryValidateBody(root, MeetingDetailsJsonPropertyAllowlists.DecisionBody, out var seen, out error))
        {
            return false;
        }

        if (!TryRequireString(root, seen, "content", out var content, out error))
        {
            return false;
        }

        document = new MeetingDetailsAddDecisionDocument(content);
        return true;
    }

    public static bool TryParseActionItem(
        JsonElement root,
        out MeetingDetailsAddActionItemDocument? document,
        out string error)
    {
        document = null;
        if (!TryValidateBody(root, MeetingDetailsJsonPropertyAllowlists.ActionItemBody, out var seen, out error))
        {
            return false;
        }

        if (!TryRequireString(root, seen, "description", out var description, out error))
        {
            return false;
        }

        Guid? ownerEmployeeId = null;
        if (seen.Contains("ownerEmployeeId") &&
            !MeetingDetailsJsonStrictObjectParser.TryParseOwnerEmployeeId(
                root.GetProperty("ownerEmployeeId"),
                out ownerEmployeeId,
                out error))
        {
            return false;
        }

        DateOnly? dueDate = null;
        if (seen.Contains("dueDate") &&
            !MeetingDetailsJsonStrictObjectParser.TryParseDueDate(
                root.GetProperty("dueDate"),
                out dueDate,
                out error))
        {
            return false;
        }

        document = new MeetingDetailsAddActionItemDocument(description, ownerEmployeeId, dueDate);
        return true;
    }

    private static bool TryValidateBody(
        JsonElement root,
        HashSet<string> allowed,
        out HashSet<string> seen,
        out string error)
    {
        seen = new HashSet<string>(StringComparer.Ordinal);
        error = string.Empty;

        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "Request body must be a JSON object.";
            return false;
        }

        return MeetingDetailsJsonStrictObjectParser.TryValidateObject(root, allowed, "body", out seen, out error);
    }

    private static bool TryRequireString(
        JsonElement root,
        HashSet<string> seen,
        string fieldName,
        out string value,
        out string error)
    {
        value = string.Empty;
        if (!seen.Contains(fieldName))
        {
            error = $"{fieldName} is required.";
            return false;
        }

        if (!MeetingDetailsJsonStrictObjectParser.TryParseOptionalString(
                root.GetProperty(fieldName),
                fieldName,
                out var parsed,
                out error) ||
            parsed is null)
        {
            error = $"{fieldName} is required.";
            return false;
        }

        value = parsed;
        return true;
    }
}
