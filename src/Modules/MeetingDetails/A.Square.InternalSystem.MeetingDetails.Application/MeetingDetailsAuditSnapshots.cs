using System.Text.Json;
using A.Square.InternalSystem.Calendar.Application;

namespace A.Square.InternalSystem.MeetingDetails.Application;

public static class MeetingDetailsAuditSnapshots
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public static readonly string[] StateMetadataKeys =
    [
        "calendar_entry_id",
        "meeting_details_id",
        "entry_type",
        "has_summary",
        "has_additional_notes",
        "discussion_point_count",
        "decision_count",
        "action_item_count",
        "recorded_by_employee_id",
    ];

    public static JsonDocument BuildStateMetadata(
        Guid calendarEntryId,
        Guid meetingDetailsId,
        string entryType,
        bool hasSummary,
        bool hasAdditionalNotes,
        int discussionPointCount,
        int decisionCount,
        int actionItemCount,
        Guid recordedByEmployeeId,
        IReadOnlyList<string>? changedFields = null)
    {
        var payload = new Dictionary<string, object?>
        {
            ["calendar_entry_id"] = calendarEntryId,
            ["meeting_details_id"] = meetingDetailsId,
            ["entry_type"] = entryType,
            ["has_summary"] = hasSummary,
            ["has_additional_notes"] = hasAdditionalNotes,
            ["discussion_point_count"] = discussionPointCount,
            ["decision_count"] = decisionCount,
            ["action_item_count"] = actionItemCount,
            ["recorded_by_employee_id"] = recordedByEmployeeId,
        };

        if (changedFields is not null)
        {
            payload["changed_fields"] = SortChangedFields(changedFields);
        }

        return JsonSerializer.SerializeToDocument(payload, SerializerOptions);
    }

    public static IReadOnlyList<string> SortChangedFields(IEnumerable<string> changedFields) =>
        changedFields
            .Distinct(StringComparer.Ordinal)
            .OrderBy(field => field, StringComparer.Ordinal)
            .ToArray();
}
