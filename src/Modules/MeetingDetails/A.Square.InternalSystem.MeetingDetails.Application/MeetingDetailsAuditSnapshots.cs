using System.Text.Json;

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
        "item_id",
        "entry_type",
        "item_kind",
        "author_employee_id",
    ];

    public static JsonDocument BuildItemAddedMetadata(
        Guid calendarEntryId,
        Guid meetingDetailsId,
        Guid itemId,
        string entryType,
        string itemKind,
        Guid authorEmployeeId)
    {
        var payload = new Dictionary<string, object?>
        {
            ["calendar_entry_id"] = calendarEntryId,
            ["meeting_details_id"] = meetingDetailsId,
            ["item_id"] = itemId,
            ["entry_type"] = entryType,
            ["item_kind"] = itemKind,
            ["author_employee_id"] = authorEmployeeId,
        };

        return JsonSerializer.SerializeToDocument(payload, SerializerOptions);
    }
}
