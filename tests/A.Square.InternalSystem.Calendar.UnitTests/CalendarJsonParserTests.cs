using System.Text.Json;
using A.Square.InternalSystem.Calendar.Api;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;

namespace A.Square.InternalSystem.Calendar.UnitTests;

public sealed class CalendarJsonParserTests
{
    private const string RowVersion = "11111111-1111-1111-1111-111111111111";

    [Fact]
    public void Create_accepts_department_meeting_allowlisted_timed_body()
    {
        var json =
            $$"""
            {
              "entryType":"DepartmentMeeting",
              "title":"Sync",
              "isAllDay":false,
              "locationType":"Unspecified",
              "startsAt":"2026-09-10T09:00:00Z",
              "endsAt":"2026-09-10T10:00:00Z",
              "timeZoneId":"Etc/UTC",
              "departmentId":"10000000-0000-0000-0000-000000000002"
            }
            """;
        using var document = JsonDocument.Parse(json);
        Assert.True(CalendarCreateJsonParser.TryParse(document.RootElement, out var create, out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal(CalendarEntryTypes.DepartmentMeeting, create!.EntryType);
        Assert.Equal("Sync", create.Title);
        Assert.False(create.IsAllDay);
        Assert.Equal(new DateTimeOffset(2026, 9, 10, 9, 0, 0, TimeSpan.Zero), create.StartsAt);
        Assert.Equal(new DateTimeOffset(2026, 9, 10, 10, 0, 0, TimeSpan.Zero), create.EndsAt);
        Assert.Equal("Etc/UTC", create.TimeZoneId);
    }

    [Theory]
    [InlineData("2026-10-15T09:00:00Z", "2026-10-15T10:00:00Z", "Etc/UTC", 9, 10)]
    [InlineData("2026-10-15T09:00:00+03:00", "2026-10-15T10:00:00+03:00", "Asia/Riyadh", 6, 7)]
    [InlineData("2026-10-15T09:00:00-05:00", "2026-10-15T10:00:00-05:00", "America/New_York", 14, 15)]
    public void Create_preserves_absolute_instants_independent_of_timeZoneId(
        string startsAt,
        string endsAt,
        string timeZoneId,
        int expectedStartUtcHour,
        int expectedEndUtcHour)
    {
        var json =
            $$"""
            {
              "entryType":"DepartmentMeeting",
              "title":"Instant Guard",
              "isAllDay":false,
              "locationType":"Unspecified",
              "startsAt":"{{startsAt}}",
              "endsAt":"{{endsAt}}",
              "timeZoneId":"{{timeZoneId}}",
              "departmentId":"10000000-0000-0000-0000-000000000002"
            }
            """;
        using var document = JsonDocument.Parse(json);
        Assert.True(CalendarCreateJsonParser.TryParse(document.RootElement, out var create, out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal(TimeSpan.Zero, create!.StartsAt!.Value.Offset);
        Assert.Equal(TimeSpan.Zero, create.EndsAt!.Value.Offset);
        Assert.Equal(expectedStartUtcHour, create.StartsAt.Value.UtcDateTime.Hour);
        Assert.Equal(expectedEndUtcHour, create.EndsAt.Value.UtcDateTime.Hour);
        Assert.Equal(timeZoneId, create.TimeZoneId);
    }

    [Fact]
    public void Create_rejects_offset_less_startsAt()
    {
        var json =
            """
            {
              "entryType":"DepartmentMeeting",
              "title":"Bad Instant",
              "isAllDay":false,
              "locationType":"Unspecified",
              "startsAt":"2026-10-15T09:00:00",
              "endsAt":"2026-10-15T10:00:00Z",
              "timeZoneId":"Etc/UTC",
              "departmentId":"10000000-0000-0000-0000-000000000002"
            }
            """;
        using var document = JsonDocument.Parse(json);
        Assert.False(CalendarCreateJsonParser.TryParse(document.RootElement, out var create, out var error));
        Assert.Null(create);
        Assert.Contains("RFC 3339", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Patch_preserves_absolute_instant_inputs()
    {
        using var zDocument = JsonDocument.Parse(
            $$"""{"startsAt":"2026-10-15T09:00:00Z","endsAt":"2026-10-15T10:00:00Z","rowVersion":"{{RowVersion}}"}""");
        Assert.True(CalendarPatchJsonParser.TryParse(
            zDocument.RootElement,
            CalendarEntryTypes.DepartmentMeeting,
            out var zPatch,
            out var zError));
        Assert.Equal(string.Empty, zError);
        Assert.Equal(new DateTimeOffset(2026, 10, 15, 9, 0, 0, TimeSpan.Zero), zPatch!.StartsAt.Value);
        Assert.Equal(new DateTimeOffset(2026, 10, 15, 10, 0, 0, TimeSpan.Zero), zPatch.EndsAt.Value);

        using var offsetDocument = JsonDocument.Parse(
            $$"""{"startsAt":"2026-10-15T09:00:00+03:00","endsAt":"2026-10-15T10:00:00-05:00","rowVersion":"{{RowVersion}}"}""");
        Assert.True(CalendarPatchJsonParser.TryParse(
            offsetDocument.RootElement,
            CalendarEntryTypes.DepartmentMeeting,
            out var offsetPatch,
            out var offsetError));
        Assert.Equal(string.Empty, offsetError);
        Assert.Equal(new DateTimeOffset(2026, 10, 15, 6, 0, 0, TimeSpan.Zero), offsetPatch!.StartsAt.Value);
        Assert.Equal(new DateTimeOffset(2026, 10, 15, 15, 0, 0, TimeSpan.Zero), offsetPatch.EndsAt.Value);
    }

    [Fact]
    public void Patch_rejects_offset_less_startsAt()
    {
        using var document = JsonDocument.Parse(
            $$"""{"startsAt":"2026-10-15T09:00:00","rowVersion":"{{RowVersion}}"}""");
        Assert.False(CalendarPatchJsonParser.TryParse(
            document.RootElement,
            CalendarEntryTypes.DepartmentMeeting,
            out _,
            out var error));
        Assert.Contains("RFC 3339", error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("""{"entryType":"DepartmentMeeting","title":"x","isAllDay":true,"locationType":"Unspecified","startDate":"2026-09-10","endDate":"2026-09-10","projectScope":null}""", "forbidden")]
    [InlineData("""{"entryType":"Project","title":"x","isAllDay":true,"locationType":"Unspecified","projectScope":"Department","departmentId":"10000000-0000-0000-0000-000000000002","startDate":"2026-09-10","endDate":"2026-09-10","startsAt":null}""", "forbidden")]
    [InlineData("""{"entryType":"ClientMeeting","title":"x","isAllDay":true,"locationType":"Unspecified","clientNameSnapshot":"Acme","startDate":"2026-09-10","endDate":"2026-09-10","departmentId":null}""", "forbidden")]
    public void Create_rejects_forbidden_even_null_properties(string json, string expectedFragment)
    {
        using var document = JsonDocument.Parse(json);
        Assert.False(CalendarCreateJsonParser.TryParse(document.RootElement, out var create, out var error));
        Assert.Null(create);
        Assert.Contains(expectedFragment, error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("""{"entryType":"DepartmentMeeting","title":"a","title":"b","isAllDay":true,"locationType":"Unspecified","startDate":"2026-09-10","endDate":"2026-09-10"}""", "Duplicate")]
    [InlineData("""{"entryType":"DepartmentMeeting","Title":"x","isAllDay":true,"locationType":"Unspecified","startDate":"2026-09-10","endDate":"2026-09-10"}""", "Unknown")]
    [InlineData("""{"entryType":"DepartmentMeeting","title":"x","isAllDay":true,"locationType":"Unspecified","startDate":"2026-09-10","endDate":"2026-09-10","visibility":"All"}""", "Unknown")]
    public void Create_rejects_duplicates_case_variants_and_unknown_properties(string json, string expectedFragment)
    {
        using var document = JsonDocument.Parse(json);
        Assert.False(CalendarCreateJsonParser.TryParse(document.RootElement, out var create, out var error));
        Assert.Null(create);
        Assert.Contains(expectedFragment, error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Patch_accepts_allowlisted_fields_and_requires_row_version()
    {
        using var document = JsonDocument.Parse(
            $$"""{"title":"Updated","rowVersion":"{{RowVersion}}"}""");
        Assert.True(CalendarPatchJsonParser.TryParse(
            document.RootElement,
            CalendarEntryTypes.DepartmentMeeting,
            out var patch,
            out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal(Guid.Parse(RowVersion), patch!.RowVersion);
        Assert.Equal(OptionalPatchValueKind.Present, patch.Title.Kind);
        Assert.Equal("Updated", patch.Title.Value);
    }

    [Theory]
    [InlineData("""{"title":"x","rowVersion":"11111111-1111-1111-1111-111111111111","entryType":"EventDate"}""", "immutable")]
    [InlineData("""{"title":"x","rowVersion":"11111111-1111-1111-1111-111111111111","status":"Cancelled"}""", "immutable")]
    [InlineData("""{"title":"x","rowVersion":"11111111-1111-1111-1111-111111111111","departmentId":"10000000-0000-0000-0000-000000000002"}""", "immutable")]
    [InlineData("""{"title":"a","title":"b","rowVersion":"11111111-1111-1111-1111-111111111111"}""", "Duplicate")]
    [InlineData("""{"Title":"x","rowVersion":"11111111-1111-1111-1111-111111111111"}""", "Unknown")]
    [InlineData("""{"rowVersion":"11111111-1111-1111-1111-111111111111"}""", "mutable")]
    public void Patch_rejects_immutable_duplicates_unknown_and_empty_bodies(string json, string expectedFragment)
    {
        using var document = JsonDocument.Parse(json);
        Assert.False(CalendarPatchJsonParser.TryParse(
            document.RootElement,
            CalendarEntryTypes.DepartmentMeeting,
            out _,
            out var error));
        Assert.Contains(expectedFragment, error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Participants_put_requires_allowlisted_body_and_rejects_unknown_or_duplicates()
    {
        using var ok = JsonDocument.Parse(
            $$"""
            {
              "rowVersion":"{{RowVersion}}",
              "internalParticipants":[{"employeeId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","participantRole":"Organizer"}],
              "externalParticipants":[]
            }
            """);
        Assert.True(CalendarParticipantsPutJsonParser.TryParse(ok.RootElement, out var document, out var error));
        Assert.Equal(string.Empty, error);
        Assert.Single(document!.InternalParticipants);
        Assert.Empty(document.ExternalParticipants);

        using var unknown = JsonDocument.Parse(
            $$"""{"rowVersion":"{{RowVersion}}","internalParticipants":[],"externalParticipants":[],"status":"Scheduled"}""");
        Assert.False(CalendarParticipantsPutJsonParser.TryParse(unknown.RootElement, out _, out var unknownError));
        Assert.Contains("Unknown", unknownError, StringComparison.OrdinalIgnoreCase);

        using var duplicate = JsonDocument.Parse(
            $$"""{"rowVersion":"{{RowVersion}}","rowVersion":"{{RowVersion}}","internalParticipants":[],"externalParticipants":[]}""");
        Assert.False(CalendarParticipantsPutJsonParser.TryParse(duplicate.RootElement, out _, out var duplicateError));
        Assert.Contains("Duplicate", duplicateError, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Create_allowed_property_sets_match_entry_type_allowlists()
    {
        var department = CalendarJsonPropertyAllowlists.CreateAllowedProperties(CalendarEntryTypes.DepartmentMeeting);
        Assert.Contains("departmentId", department);
        Assert.DoesNotContain("clientNameSnapshot", department);
        Assert.Contains("projectScope", CalendarJsonPropertyAllowlists.CreateForbiddenProperties(CalendarEntryTypes.DepartmentMeeting));

        var project = CalendarJsonPropertyAllowlists.CreateAllowedProperties(CalendarEntryTypes.Project);
        Assert.Contains("projectScope", project);
        Assert.Contains("startsAt", CalendarJsonPropertyAllowlists.CreateForbiddenProperties(CalendarEntryTypes.Project));
        Assert.DoesNotContain("internalParticipants", project);
    }

    [Theory]
    [InlineData("""{"entryType":"DepartmentMeeting","title":"x","isAllDay":true,"locationType":"Unspecified","startDate":"2026-09-10","endDate":"2026-09-10"}""", "departmentId")]
    [InlineData("""{"entryType":"Project","title":"x","isAllDay":true,"locationType":"Unspecified","startDate":"2026-09-10","endDate":"2026-09-10"}""", "projectScope")]
    [InlineData("""{"entryType":"Project","title":"x","isAllDay":true,"locationType":"Unspecified","projectScope":"Department","startDate":"2026-09-10","endDate":"2026-09-10"}""", "departmentId")]
    [InlineData("""{"entryType":"ClientMeeting","title":"x","isAllDay":true,"locationType":"Unspecified","startDate":"2026-09-10","endDate":"2026-09-10"}""", "clientNameSnapshot")]
    public void Create_rejects_missing_type_required_properties_before_authorization(string json, string expectedFragment)
    {
        using var document = JsonDocument.Parse(json);
        Assert.False(CalendarCreateJsonParser.TryParse(document.RootElement, out var create, out var error));
        Assert.Null(create);
        Assert.Contains(expectedFragment, error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Create_rejects_invalid_project_scope_shape()
    {
        using var document = JsonDocument.Parse(
            """
            {
              "entryType":"Project",
              "title":"x",
              "isAllDay":true,
              "locationType":"Unspecified",
              "projectScope":"Nope",
              "startDate":"2026-09-10",
              "endDate":"2026-09-10"
            }
            """);
        Assert.False(CalendarCreateJsonParser.TryParse(document.RootElement, out _, out var error));
        Assert.Contains("projectScope", error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("""{"employeeId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","participantRole":"Organizer","jobTitle":"Engineer"}""", "Unknown")]
    [InlineData("""{"employeeId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","participantRole":"Organizer","DisplayName":"Ada"}""", "Unknown")]
    [InlineData("""{"EmployeeId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","participantRole":"Organizer"}""", "Unknown")]
    [InlineData("""{"employeeId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","employeeId":"bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb","participantRole":"Organizer"}""", "Duplicate")]
    [InlineData("""{"employeeId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","participantRole":"Organizer","participantRole":"Attendee"}""", "Duplicate")]
    public void Create_rejects_strict_nested_internal_participant_properties(string itemJson, string expectedFragment)
    {
        var json =
            $$"""
            {
              "entryType":"DepartmentMeeting",
              "title":"x",
              "isAllDay":true,
              "locationType":"Unspecified",
              "startDate":"2026-09-10",
              "endDate":"2026-09-10",
              "departmentId":"10000000-0000-0000-0000-000000000002",
              "internalParticipants":[{{itemJson}}]
            }
            """;
        using var document = JsonDocument.Parse(json);
        Assert.False(CalendarCreateJsonParser.TryParse(document.RootElement, out _, out var error));
        Assert.Contains(expectedFragment, error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("""{"displayName":"Guest","email":"a@b.test","organizationName":"Acme","phone":"1"}""", "Unknown")]
    [InlineData("""{"DisplayName":"Guest"}""", "Unknown")]
    [InlineData("""{"displayName":"Guest","displayName":"Other"}""", "Duplicate")]
    public void Create_rejects_strict_nested_external_participant_properties(string itemJson, string expectedFragment)
    {
        var json =
            $$"""
            {
              "entryType":"ClientMeeting",
              "title":"x",
              "isAllDay":true,
              "locationType":"Unspecified",
              "startDate":"2026-09-10",
              "endDate":"2026-09-10",
              "clientNameSnapshot":"Acme",
              "externalParticipants":[{{itemJson}}]
            }
            """;
        using var document = JsonDocument.Parse(json);
        Assert.False(CalendarCreateJsonParser.TryParse(document.RootElement, out _, out var error));
        Assert.Contains(expectedFragment, error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("""{"employeeId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","participantRole":"Organizer","department":"Marketing"}""", "Unknown")]
    [InlineData("""{"employeeId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","ParticipantRole":"Organizer"}""", "Unknown")]
    [InlineData("""{"employeeId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","employeeId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","participantRole":"Organizer"}""", "Duplicate")]
    public void Put_rejects_strict_nested_internal_participant_properties(string itemJson, string expectedFragment)
    {
        var json =
            $$"""
            {
              "rowVersion":"{{RowVersion}}",
              "internalParticipants":[{{itemJson}}],
              "externalParticipants":[]
            }
            """;
        using var document = JsonDocument.Parse(json);
        Assert.False(CalendarParticipantsPutJsonParser.TryParse(document.RootElement, out _, out var error));
        Assert.Contains(expectedFragment, error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("""{"displayName":"Guest","workEmail":"a@b.test"}""", "Unknown")]
    [InlineData("""{"externalParticipantId":"cccccccc-cccc-cccc-cccc-cccccccccccc","DisplayName":"Guest"}""", "Unknown")]
    [InlineData("""{"displayName":"Guest","externalParticipantId":"cccccccc-cccc-cccc-cccc-cccccccccccc","externalParticipantId":"cccccccc-cccc-cccc-cccc-cccccccccccc"}""", "Duplicate")]
    public void Put_rejects_strict_nested_external_participant_properties(string itemJson, string expectedFragment)
    {
        var json =
            $$"""
            {
              "rowVersion":"{{RowVersion}}",
              "internalParticipants":[{"employeeId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","participantRole":"Organizer"}],
              "externalParticipants":[{{itemJson}}]
            }
            """;
        using var document = JsonDocument.Parse(json);
        Assert.False(CalendarParticipantsPutJsonParser.TryParse(document.RootElement, out _, out var error));
        Assert.Contains(expectedFragment, error, StringComparison.OrdinalIgnoreCase);
    }
}
