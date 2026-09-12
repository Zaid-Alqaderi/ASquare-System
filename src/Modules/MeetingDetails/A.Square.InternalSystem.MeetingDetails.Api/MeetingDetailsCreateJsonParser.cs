using System.Text.Json;
using A.Square.InternalSystem.MeetingDetails.Application;

namespace A.Square.InternalSystem.MeetingDetails.Api;

internal static class MeetingDetailsCreateJsonParser
{
    public static bool TryParse(JsonElement root, out MeetingDetailsCreateDocument? document, out string error)
    {
        document = null;
        error = string.Empty;

        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "Create body must be a JSON object.";
            return false;
        }

        if (!MeetingDetailsJsonStrictObjectParser.TryValidateObject(
                root,
                MeetingDetailsJsonPropertyAllowlists.CreateBody,
                "create body",
                out var seen,
                out error))
        {
            // Retarget object-label wording for top-level body.
            if (error.Contains("items must be objects", StringComparison.Ordinal))
            {
                error = "Create body must be a JSON object.";
            }

            return false;
        }

        string? summary = null;
        string? additionalNotes = null;
        IReadOnlyList<MeetingDetailsDiscussionPointInput>? discussionPoints = null;
        IReadOnlyList<MeetingDetailsDecisionInput>? decisions = null;
        IReadOnlyList<MeetingDetailsActionItemInput>? actionItems = null;

        foreach (var property in root.EnumerateObject())
        {
            switch (property.Name)
            {
                case "summary":
                    if (!MeetingDetailsJsonStrictObjectParser.TryParseOptionalString(
                            property.Value,
                            "summary",
                            out summary,
                            out error))
                    {
                        return false;
                    }

                    break;

                case "additionalNotes":
                    if (!MeetingDetailsJsonStrictObjectParser.TryParseOptionalString(
                            property.Value,
                            "additionalNotes",
                            out additionalNotes,
                            out error))
                    {
                        return false;
                    }

                    break;

                case "discussionPoints":
                    if (!TryParseDiscussionPoints(property.Value, out discussionPoints, out error))
                    {
                        return false;
                    }

                    break;

                case "decisions":
                    if (!TryParseDecisions(property.Value, out decisions, out error))
                    {
                        return false;
                    }

                    break;

                case "actionItems":
                    if (!TryParseActionItems(property.Value, out actionItems, out error))
                    {
                        return false;
                    }

                    break;
            }
        }

        _ = seen;
        document = new MeetingDetailsCreateDocument(
            summary,
            additionalNotes,
            discussionPoints,
            decisions,
            actionItems);
        return true;
    }

    internal static bool TryParseDiscussionPoints(
        JsonElement value,
        out IReadOnlyList<MeetingDetailsDiscussionPointInput>? items,
        out string error)
    {
        items = null;
        error = string.Empty;
        if (value.ValueKind != JsonValueKind.Array)
        {
            error = "discussionPoints must be an array.";
            return false;
        }

        var list = new List<MeetingDetailsDiscussionPointInput>();
        foreach (var element in value.EnumerateArray())
        {
            if (!MeetingDetailsJsonStrictObjectParser.TryValidateObject(
                    element,
                    MeetingDetailsJsonPropertyAllowlists.DiscussionPointItem,
                    "discussionPoints",
                    out var seen,
                    out error))
            {
                return false;
            }

            if (!seen.Contains("content"))
            {
                error = "discussionPoints.content is required.";
                return false;
            }

            if (!MeetingDetailsJsonStrictObjectParser.TryParseOptionalString(
                    element.GetProperty("content"),
                    "discussionPoints.content",
                    out var content,
                    out error) ||
                content is null)
            {
                error = "discussionPoints.content is required.";
                return false;
            }

            list.Add(new MeetingDetailsDiscussionPointInput(content));
        }

        items = list;
        return true;
    }

    internal static bool TryParseDecisions(
        JsonElement value,
        out IReadOnlyList<MeetingDetailsDecisionInput>? items,
        out string error)
    {
        items = null;
        error = string.Empty;
        if (value.ValueKind != JsonValueKind.Array)
        {
            error = "decisions must be an array.";
            return false;
        }

        var list = new List<MeetingDetailsDecisionInput>();
        foreach (var element in value.EnumerateArray())
        {
            if (!MeetingDetailsJsonStrictObjectParser.TryValidateObject(
                    element,
                    MeetingDetailsJsonPropertyAllowlists.DecisionItem,
                    "decisions",
                    out var seen,
                    out error))
            {
                return false;
            }

            if (!seen.Contains("content"))
            {
                error = "decisions.content is required.";
                return false;
            }

            if (!MeetingDetailsJsonStrictObjectParser.TryParseOptionalString(
                    element.GetProperty("content"),
                    "decisions.content",
                    out var content,
                    out error) ||
                content is null)
            {
                error = "decisions.content is required.";
                return false;
            }

            list.Add(new MeetingDetailsDecisionInput(content));
        }

        items = list;
        return true;
    }

    internal static bool TryParseActionItems(
        JsonElement value,
        out IReadOnlyList<MeetingDetailsActionItemInput>? items,
        out string error)
    {
        items = null;
        error = string.Empty;
        if (value.ValueKind != JsonValueKind.Array)
        {
            error = "actionItems must be an array.";
            return false;
        }

        var list = new List<MeetingDetailsActionItemInput>();
        foreach (var element in value.EnumerateArray())
        {
            if (!MeetingDetailsJsonStrictObjectParser.TryValidateObject(
                    element,
                    MeetingDetailsJsonPropertyAllowlists.ActionItemItem,
                    "actionItems",
                    out var seen,
                    out error))
            {
                return false;
            }

            if (!seen.Contains("description"))
            {
                error = "actionItems.description is required.";
                return false;
            }

            if (!MeetingDetailsJsonStrictObjectParser.TryParseOptionalString(
                    element.GetProperty("description"),
                    "actionItems.description",
                    out var description,
                    out error) ||
                description is null)
            {
                error = "actionItems.description is required.";
                return false;
            }

            Guid? ownerEmployeeId = null;
            if (seen.Contains("ownerEmployeeId") &&
                !MeetingDetailsJsonStrictObjectParser.TryParseOwnerEmployeeId(
                    element.GetProperty("ownerEmployeeId"),
                    out ownerEmployeeId,
                    out error))
            {
                return false;
            }

            DateOnly? dueDate = null;
            if (seen.Contains("dueDate") &&
                !MeetingDetailsJsonStrictObjectParser.TryParseDueDate(
                    element.GetProperty("dueDate"),
                    out dueDate,
                    out error))
            {
                return false;
            }

            list.Add(new MeetingDetailsActionItemInput(description, ownerEmployeeId, dueDate));
        }

        items = list;
        return true;
    }
}
