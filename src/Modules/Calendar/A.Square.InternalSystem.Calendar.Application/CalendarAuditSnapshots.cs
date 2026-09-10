using System.Text.Json;
using A.Square.InternalSystem.Calendar.Domain;

namespace A.Square.InternalSystem.Calendar.Application;

public static class CalendarAuditSnapshots
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public static readonly string[] ChangedFieldCodes =
    [
        "title",
        "description",
        "client_name_snapshot",
        "is_all_day",
        "start_date",
        "end_date",
        "starts_at",
        "ends_at",
        "time_zone_id",
        "location_type",
        "location_text",
        "online_meeting_url",
    ];

    public static JsonDocument BuildSafeEntrySnapshot(
        CalendarEntry entry,
        IReadOnlyList<CalendarAuditParticipantItem>? activeParticipants = null,
        IReadOnlyList<string>? changedFields = null)
    {
        var payload = new Dictionary<string, object?>
        {
            ["entry_type"] = entry.EntryType,
            ["title"] = entry.Title,
            ["project_scope"] = entry.ProjectScope,
            ["department_id"] = entry.DepartmentId,
            ["client_name_snapshot"] = entry.ClientNameSnapshot,
            ["is_all_day"] = entry.IsAllDay,
            ["start_date"] = FormatDate(entry.StartDate),
            ["end_date"] = FormatDate(entry.EndDate),
            ["starts_at"] = FormatInstant(entry.StartsAt),
            ["ends_at"] = FormatInstant(entry.EndsAt),
            ["time_zone_id"] = entry.TimeZoneId,
            ["location_type"] = entry.LocationType,
            ["status"] = entry.Status,
            ["created_by_employee_id"] = entry.CreatedByEmployeeId,
            ["cancelled_by_employee_id"] = entry.CancelledByEmployeeId,
            ["cancelled_at"] = FormatInstant(entry.CancelledAt),
            ["archived_by_employee_id"] = entry.ArchivedByEmployeeId,
            ["archived_at"] = FormatInstant(entry.ArchivedAt),
            ["has_description"] = entry.Description is not null,
            ["has_location_text"] = entry.LocationText is not null,
            ["has_online_meeting_url"] = entry.OnlineMeetingUrl is not null,
        };

        if (activeParticipants is not null)
        {
            payload["active_participants"] = ToParticipantDictionaries(activeParticipants);
        }

        if (changedFields is not null)
        {
            payload["changed_fields"] = SortChangedFields(changedFields);
        }

        return JsonSerializer.SerializeToDocument(payload, SerializerOptions);
    }

    public static JsonDocument BuildLifecycleSnapshot(CalendarEntry entry)
    {
        var payload = new Dictionary<string, object?>
        {
            ["entry_type"] = entry.EntryType,
            ["title"] = entry.Title,
            ["status"] = entry.Status,
            ["created_by_employee_id"] = entry.CreatedByEmployeeId,
            ["cancelled_by_employee_id"] = entry.CancelledByEmployeeId,
            ["cancelled_at"] = FormatInstant(entry.CancelledAt),
            ["archived_by_employee_id"] = entry.ArchivedByEmployeeId,
            ["archived_at"] = FormatInstant(entry.ArchivedAt),
            ["has_description"] = entry.Description is not null,
            ["has_location_text"] = entry.LocationText is not null,
            ["has_online_meeting_url"] = entry.OnlineMeetingUrl is not null,
        };

        return JsonSerializer.SerializeToDocument(payload, SerializerOptions);
    }

    public static JsonDocument BuildParticipantsSnapshot(
        IReadOnlyList<CalendarAuditParticipantItem> activeParticipants)
    {
        var payload = new Dictionary<string, object?>
        {
            ["active_participants"] = ToParticipantDictionaries(activeParticipants),
        };

        return JsonSerializer.SerializeToDocument(payload, SerializerOptions);
    }

    public static IReadOnlyList<string> SortChangedFields(IEnumerable<string> changedFields) =>
        changedFields
            .Distinct(StringComparer.Ordinal)
            .OrderBy(field => field, StringComparer.Ordinal)
            .ToArray();

    public static IReadOnlyList<CalendarAuditParticipantItem> OrderParticipantItems(
        IEnumerable<CalendarAuditParticipantItem> items) =>
        items
            .OrderBy(item => item.Kind == CalendarAuditParticipantKinds.Internal ? 0 : 1)
            .ThenBy(item =>
                item.Kind == CalendarAuditParticipantKinds.Internal
                    ? RoleSortKey(item.ParticipantRole)
                    : 0)
            .ThenBy(item => item.SortEmployeeId ?? Guid.Empty)
            .ThenBy(item => item.SortDisplayName ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(item => item.ParticipantId)
            .ToArray();

    public static CalendarAuditParticipantItem InternalItem(
        Guid participantId,
        string participantRole,
        Guid employeeId) =>
        new(
            ParticipantId: participantId,
            Kind: CalendarAuditParticipantKinds.Internal,
            ParticipantRole: participantRole,
            SortEmployeeId: employeeId,
            SortDisplayName: null);

    public static CalendarAuditParticipantItem ExternalItem(
        Guid participantId,
        string displayName) =>
        new(
            ParticipantId: participantId,
            Kind: CalendarAuditParticipantKinds.External,
            ParticipantRole: null,
            SortEmployeeId: null,
            SortDisplayName: displayName);

    private static int RoleSortKey(string? role) =>
        string.Equals(role, CalendarParticipantRoles.Organizer, StringComparison.Ordinal) ? 0 : 1;

    private static List<Dictionary<string, object?>> ToParticipantDictionaries(
        IReadOnlyList<CalendarAuditParticipantItem> items)
    {
        var ordered = OrderParticipantItems(items);
        var result = new List<Dictionary<string, object?>>(ordered.Count);
        foreach (var item in ordered)
        {
            if (item.Kind == CalendarAuditParticipantKinds.Internal)
            {
                result.Add(new Dictionary<string, object?>
                {
                    ["participant_id"] = item.ParticipantId,
                    ["kind"] = item.Kind,
                    ["participant_role"] = item.ParticipantRole,
                });
            }
            else
            {
                result.Add(new Dictionary<string, object?>
                {
                    ["participant_id"] = item.ParticipantId,
                    ["kind"] = item.Kind,
                });
            }
        }

        return result;
    }

    private static string? FormatDate(DateOnly? value) =>
        value?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static string? FormatInstant(DateTimeOffset? value) =>
        value?.UtcDateTime.ToString(
            "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'",
            System.Globalization.CultureInfo.InvariantCulture);
}

public static class CalendarAuditParticipantKinds
{
    public const string Internal = "Internal";
    public const string External = "External";
}

public sealed record CalendarAuditParticipantItem(
    Guid ParticipantId,
    string Kind,
    string? ParticipantRole,
    Guid? SortEmployeeId,
    string? SortDisplayName);
