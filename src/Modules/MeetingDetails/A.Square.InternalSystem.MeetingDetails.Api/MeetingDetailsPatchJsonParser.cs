using System.Text.Json;
using A.Square.InternalSystem.MeetingDetails.Application;

namespace A.Square.InternalSystem.MeetingDetails.Api;

internal static class MeetingDetailsPatchJsonParser
{
    public static bool TryParse(JsonElement root, out MeetingDetailsPatchDocument? document, out string error)
    {
        document = null;
        error = string.Empty;

        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "Patch body must be a JSON object.";
            return false;
        }

        if (!MeetingDetailsJsonStrictObjectParser.TryValidateObject(
                root,
                MeetingDetailsJsonPropertyAllowlists.PatchBody,
                "patch body",
                out var seen,
                out error))
        {
            if (error.Contains("items must be objects", StringComparison.Ordinal))
            {
                error = "Patch body must be a JSON object.";
            }

            return false;
        }

        if (!seen.Contains("rowVersion"))
        {
            error = "rowVersion is required.";
            return false;
        }

        if (!MeetingDetailsJsonStrictObjectParser.TryParseRowVersion(
                root.GetProperty("rowVersion"),
                out var rowVersion,
                out error))
        {
            return false;
        }

        var editablePresent =
            seen.Contains("summary") ||
            seen.Contains("additionalNotes") ||
            seen.Contains("discussionPoints") ||
            seen.Contains("decisions") ||
            seen.Contains("actionItems");
        if (!editablePresent)
        {
            error = "Patch body must include at least one editable field.";
            return false;
        }

        bool summarySpecified = seen.Contains("summary");
        string? summary = null;
        if (summarySpecified &&
            !MeetingDetailsJsonStrictObjectParser.TryParseOptionalString(
                root.GetProperty("summary"),
                "summary",
                out summary,
                out error))
        {
            return false;
        }

        bool additionalNotesSpecified = seen.Contains("additionalNotes");
        string? additionalNotes = null;
        if (additionalNotesSpecified &&
            !MeetingDetailsJsonStrictObjectParser.TryParseOptionalString(
                root.GetProperty("additionalNotes"),
                "additionalNotes",
                out additionalNotes,
                out error))
        {
            return false;
        }

        bool discussionSpecified = seen.Contains("discussionPoints");
        IReadOnlyList<MeetingDetailsDiscussionPointInput>? discussionPoints = null;
        if (discussionSpecified &&
            !MeetingDetailsCreateJsonParser.TryParseDiscussionPoints(
                root.GetProperty("discussionPoints"),
                out discussionPoints,
                out error))
        {
            return false;
        }

        bool decisionsSpecified = seen.Contains("decisions");
        IReadOnlyList<MeetingDetailsDecisionInput>? decisions = null;
        if (decisionsSpecified &&
            !MeetingDetailsCreateJsonParser.TryParseDecisions(
                root.GetProperty("decisions"),
                out decisions,
                out error))
        {
            return false;
        }

        bool actionItemsSpecified = seen.Contains("actionItems");
        IReadOnlyList<MeetingDetailsActionItemInput>? actionItems = null;
        if (actionItemsSpecified &&
            !MeetingDetailsCreateJsonParser.TryParseActionItems(
                root.GetProperty("actionItems"),
                out actionItems,
                out error))
        {
            return false;
        }

        document = new MeetingDetailsPatchDocument(
            rowVersion,
            summarySpecified,
            summary,
            additionalNotesSpecified,
            additionalNotes,
            discussionSpecified,
            discussionPoints,
            decisionsSpecified,
            decisions,
            actionItemsSpecified,
            actionItems);
        return true;
    }
}
