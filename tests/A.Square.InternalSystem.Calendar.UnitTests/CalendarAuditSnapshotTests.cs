using System.Text.Json;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Calendar.UnitTests;

public sealed class CalendarAuditSnapshotTests
{
    private static readonly string[] ForbiddenKeys =
    [
        "description",
        "location_text",
        "online_meeting_url",
        "email",
        "organization_name",
        "display_name",
        "participant_role_external",
    ];

    [Fact]
    public void BuildSafeEntrySnapshot_exposes_allowlisted_keys_and_flags_not_raw_sensitive_text()
    {
        var entry = NewEntry(description: "secret bio", locationText: "Room 1", onlineMeetingUrl: "https://meet.example/x");
        using var document = CalendarAuditSnapshots.BuildSafeEntrySnapshot(entry);
        var root = document.RootElement;

        Assert.Equal(CalendarEntryTypes.DepartmentMeeting, root.GetProperty("entry_type").GetString());
        Assert.Equal("Kickoff", root.GetProperty("title").GetString());
        Assert.True(root.GetProperty("has_description").GetBoolean());
        Assert.True(root.GetProperty("has_location_text").GetBoolean());
        Assert.True(root.GetProperty("has_online_meeting_url").GetBoolean());
        Assert.False(root.TryGetProperty("description", out _));
        Assert.False(root.TryGetProperty("location_text", out _));
        Assert.False(root.TryGetProperty("online_meeting_url", out _));
        AssertNoForbiddenKeys(root);
    }

    [Fact]
    public void BuildLifecycleSnapshot_uses_lifecycle_key_set_without_schedule_fields()
    {
        var entry = NewEntry();
        using var document = CalendarAuditSnapshots.BuildLifecycleSnapshot(entry);
        var names = document.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray();

        Assert.Equal(
            [
                "archived_at",
                "archived_by_employee_id",
                "cancelled_at",
                "cancelled_by_employee_id",
                "created_by_employee_id",
                "entry_type",
                "has_description",
                "has_location_text",
                "has_online_meeting_url",
                "status",
                "title",
            ],
            names);
        AssertNoForbiddenKeys(document.RootElement);
    }

    [Fact]
    public void BuildParticipantsSnapshot_orders_and_omits_external_pii()
    {
        var organizerId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var attendeeId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var externalId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var items = new[]
        {
            CalendarAuditSnapshots.ExternalItem(externalId, "Zara Client"),
            CalendarAuditSnapshots.InternalItem(attendeeId, CalendarParticipantRoles.Attendee, Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")),
            CalendarAuditSnapshots.InternalItem(organizerId, CalendarParticipantRoles.Organizer, Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")),
        };

        using var document = CalendarAuditSnapshots.BuildParticipantsSnapshot(items);
        var participants = document.RootElement.GetProperty("active_participants").EnumerateArray().ToArray();
        Assert.Equal(3, participants.Length);
        Assert.Equal("Internal", participants[0].GetProperty("kind").GetString());
        Assert.Equal(CalendarParticipantRoles.Organizer, participants[0].GetProperty("participant_role").GetString());
        Assert.Equal(organizerId, participants[0].GetProperty("participant_id").GetGuid());
        Assert.Equal("Internal", participants[1].GetProperty("kind").GetString());
        Assert.Equal(CalendarParticipantRoles.Attendee, participants[1].GetProperty("participant_role").GetString());
        Assert.Equal("External", participants[2].GetProperty("kind").GetString());
        Assert.False(participants[2].TryGetProperty("participant_role", out _));
        Assert.False(participants[2].TryGetProperty("display_name", out _));
        Assert.False(participants[2].TryGetProperty("email", out _));
        AssertNoForbiddenKeys(document.RootElement);
    }

    [Fact]
    public void SortChangedFields_is_ordinal_sorted_and_deduped_from_allowlist_codes()
    {
        var sorted = CalendarAuditSnapshots.SortChangedFields(
        [
            "title",
            "online_meeting_url",
            "description",
            "title",
            "starts_at",
        ]);
        Assert.Equal(["description", "online_meeting_url", "starts_at", "title"], sorted);

        using var document = CalendarAuditSnapshots.BuildSafeEntrySnapshot(
            NewEntry(),
            changedFields: ["ends_at", "title", "location_type"]);
        var fields = document.RootElement.GetProperty("changed_fields").EnumerateArray()
            .Select(item => item.GetString())
            .ToArray();
        Assert.Equal(["ends_at", "location_type", "title"], fields);
        Assert.All(fields, field => Assert.Contains(field!, CalendarAuditSnapshots.ChangedFieldCodes));
    }

    private static void AssertNoForbiddenKeys(JsonElement root)
    {
        foreach (var property in root.EnumerateObject())
        {
            Assert.DoesNotContain(property.Name, ForbiddenKeys);
            if (property.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in property.Value.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object)
                    {
                        AssertNoForbiddenKeys(item);
                    }
                }
            }
        }
    }

    private static CalendarEntry NewEntry(
        string? description = null,
        string? locationText = null,
        string? onlineMeetingUrl = null) =>
        new(
            id: Guid.Parse("99999999-9999-9999-9999-999999999999"),
            entryType: CalendarEntryTypes.DepartmentMeeting,
            title: "Kickoff",
            description: description,
            projectScope: null,
            departmentId: WellKnownDepartmentIds.Marketing,
            clientNameSnapshot: null,
            isAllDay: false,
            startDate: null,
            endDate: null,
            startsAt: new DateTimeOffset(2026, 9, 10, 9, 0, 0, TimeSpan.Zero),
            endsAt: new DateTimeOffset(2026, 9, 10, 10, 0, 0, TimeSpan.Zero),
            timeZoneId: "Etc/UTC",
            locationType: locationText is null && onlineMeetingUrl is null
                ? CalendarLocationTypes.Unspecified
                : onlineMeetingUrl is null
                    ? CalendarLocationTypes.Physical
                    : locationText is null
                        ? CalendarLocationTypes.Online
                        : CalendarLocationTypes.Hybrid,
            locationText: locationText,
            onlineMeetingUrl: onlineMeetingUrl,
            status: CalendarEntryStatuses.Scheduled,
            createdByEmployeeId: Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            cancelledByEmployeeId: null,
            cancelledAt: null,
            archivedByEmployeeId: null,
            archivedAt: null,
            createdAt: new DateTimeOffset(2026, 9, 9, 0, 0, 0, TimeSpan.Zero),
            updatedAt: new DateTimeOffset(2026, 9, 9, 0, 0, 0, TimeSpan.Zero),
            rowVersion: Guid.Parse("11111111-1111-1111-1111-111111111111"));
}
