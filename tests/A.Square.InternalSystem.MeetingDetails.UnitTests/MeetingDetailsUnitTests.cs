using System.Collections.Immutable;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.MeetingDetails.Api;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.MeetingDetails.Domain;

namespace A.Square.InternalSystem.MeetingDetails.UnitTests;

public sealed class MeetingDetailsAuthorizationTests
{
    private static readonly Guid MarketingId = WellKnownDepartmentIds.Marketing;
    private static readonly Guid SomeoneId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Theory]
    [InlineData(MeetingDetailsAuthorization.DepartmentMeeting)]
    [InlineData(MeetingDetailsAuthorization.ClientMeeting)]
    [InlineData(MeetingDetailsAuthorization.OnSiteMeeting)]
    public void Participant_can_manage_any_eligible_meeting(string entryType)
    {
        var participant = Context(SomeoneId, roles: [new ActiveRoleGrant("Employee", null)]);

        Assert.True(MeetingDetailsAuthorization.CanManage(participant, entryType, callerIsParticipant: true));
    }

    [Theory]
    [InlineData(MeetingDetailsAuthorization.DepartmentMeeting)]
    [InlineData(MeetingDetailsAuthorization.ClientMeeting)]
    [InlineData(MeetingDetailsAuthorization.OnSiteMeeting)]
    public void Non_participant_without_ceo_or_administration_cannot_manage(string entryType)
    {
        var outsider = Context(
            SomeoneId,
            roles: [new ActiveRoleGrant("HeadOfDepartment", MarketingId)]);

        Assert.False(MeetingDetailsAuthorization.CanManage(outsider, entryType, callerIsParticipant: false));
    }

    [Theory]
    [InlineData(MeetingDetailsAuthorization.DepartmentMeeting)]
    [InlineData(MeetingDetailsAuthorization.ClientMeeting)]
    [InlineData(MeetingDetailsAuthorization.OnSiteMeeting)]
    public void Ceo_can_manage_without_being_a_participant(string entryType)
    {
        var ceo = Context(SomeoneId, roles: [new ActiveRoleGrant("CEO", null)]);

        Assert.True(MeetingDetailsAuthorization.CanManage(ceo, entryType, callerIsParticipant: false));
    }

    [Theory]
    [InlineData(MeetingDetailsAuthorization.DepartmentMeeting)]
    [InlineData(MeetingDetailsAuthorization.ClientMeeting)]
    [InlineData(MeetingDetailsAuthorization.OnSiteMeeting)]
    public void Global_administration_can_manage_without_being_a_participant(string entryType)
    {
        var administration = Context(Guid.NewGuid(), roles: [new ActiveRoleGrant("Administration", null)]);

        Assert.True(MeetingDetailsAuthorization.CanManage(administration, entryType, callerIsParticipant: false));
    }

    [Fact]
    public void Participation_does_not_grant_access_to_ineligible_entry_types()
    {
        var participant = Context(SomeoneId, roles: [new ActiveRoleGrant("Employee", null)]);

        Assert.False(MeetingDetailsAuthorization.CanManage(participant, MeetingDetailsAuthorization.EventDate, callerIsParticipant: true));
        Assert.False(MeetingDetailsAuthorization.CanManage(participant, MeetingDetailsAuthorization.Project, callerIsParticipant: true));
    }

    [Fact]
    public void Eligibility_excludes_EventDate_and_Project()
    {
        Assert.True(MeetingDetailsAuthorization.IsEligible(MeetingDetailsAuthorization.DepartmentMeeting));
        Assert.False(MeetingDetailsAuthorization.IsEligible(MeetingDetailsAuthorization.EventDate));
        Assert.False(MeetingDetailsAuthorization.IsEligible(MeetingDetailsAuthorization.Project));
    }

    private static CurrentEmployeeAuthorizationContext Context(
        Guid employeeId,
        Guid? activeDepartmentId = null,
        ActiveRoleGrant[]? roles = null,
        ActiveOrganizationalGroup[]? groups = null) =>
        new(
            employeeId,
            "Active",
            activeDepartmentId,
            (roles ?? []).ToImmutableArray(),
            (groups ?? []).ToImmutableArray());
}

public sealed class MeetingDetailsFieldNormalizationTests
{
    [Fact]
    public void Required_text_is_trimmed_with_interior_whitespace_preserved()
    {
        Assert.True(MeetingDetailsFieldNormalization.TryNormalizeRequiredFreeText(
            "  hello\tworld  ",
            4000,
            "content",
            out var normalized,
            out var error));
        Assert.Equal("hello\tworld", normalized);
        Assert.Null(error);
    }

    [Fact]
    public void Required_text_rejects_blank_input()
    {
        Assert.False(MeetingDetailsFieldNormalization.TryNormalizeRequiredFreeText(
            " \t\n\r",
            4000,
            "content",
            out _,
            out var error));
        Assert.Contains("meaningful", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Required_text_rejects_null_input()
    {
        Assert.False(MeetingDetailsFieldNormalization.TryNormalizeRequiredFreeText(
            null,
            4000,
            "content",
            out _,
            out var error));
        Assert.Contains("required", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Nbsp_only_is_rejected()
    {
        Assert.False(MeetingDetailsFieldNormalization.TryNormalizeRequiredFreeText(
            "  ",
            4000,
            "content",
            out _,
            out var error));
        Assert.Contains("meaningful", error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("\u0000")]
    [InlineData("ok\u0001")]
    [InlineData("bell\u0007")]
    [InlineData("\u001Ftail")]
    public void Forbidden_control_characters_are_rejected(string value)
    {
        Assert.True(MeetingDetailsFieldNormalization.ContainsForbiddenControlCharacters(value));
        Assert.False(MeetingDetailsFieldNormalization.TryNormalizeRequiredFreeText(
            value,
            2000,
            "content",
            out _,
            out var error));
        Assert.Contains("control characters", error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("tab\tok")]
    [InlineData("lf\nok")]
    [InlineData("cr\rok")]
    [InlineData("mixed\t\n\rok")]
    public void Tab_lf_cr_control_characters_are_allowed(string value)
    {
        Assert.False(MeetingDetailsFieldNormalization.ContainsForbiddenControlCharacters(value));
        Assert.True(MeetingDetailsFieldNormalization.TryNormalizeRequiredFreeText(
            value,
            4000,
            "content",
            out var normalized,
            out var error));
        Assert.Equal(value, normalized);
        Assert.Null(error);
    }
}

public sealed class MeetingDetailsParserTests
{
    [Fact]
    public void Note_parser_requires_content_and_rejects_unknown_property()
    {
        Assert.False(MeetingDetailsAddJsonParsers.TryParseNote(
            JsonDocument.Parse("""{}""").RootElement, out _, out var missing));
        Assert.Contains("content", missing, StringComparison.Ordinal);

        Assert.False(MeetingDetailsAddJsonParsers.TryParseNote(
            JsonDocument.Parse("""{"content":"ok","extra":1}""").RootElement, out _, out var unknown));
        Assert.Contains("extra", unknown, StringComparison.Ordinal);

        Assert.True(MeetingDetailsAddJsonParsers.TryParseNote(
            JsonDocument.Parse("""{"content":"ok"}""").RootElement, out var document, out _));
        Assert.Equal("ok", document!.Content);
    }

    [Fact]
    public void DiscussionPoint_and_Decision_parsers_require_content()
    {
        Assert.True(MeetingDetailsAddJsonParsers.TryParseDiscussionPoint(
            JsonDocument.Parse("""{"content":"Kickoff"}""").RootElement, out var point, out _));
        Assert.Equal("Kickoff", point!.Content);

        Assert.True(MeetingDetailsAddJsonParsers.TryParseDecision(
            JsonDocument.Parse("""{"content":"Ship it"}""").RootElement, out var decision, out _));
        Assert.Equal("Ship it", decision!.Content);

        Assert.False(MeetingDetailsAddJsonParsers.TryParseDiscussionPoint(
            JsonDocument.Parse("""{"content":"ok","displayOrder":1}""").RootElement, out _, out var orderError));
        Assert.Contains("displayOrder", orderError, StringComparison.Ordinal);

        Assert.False(MeetingDetailsAddJsonParsers.TryParseDecision(
            JsonDocument.Parse("""{"content":"ok","id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"}""").RootElement, out _, out var idError));
        Assert.Contains("'id'", idError, StringComparison.Ordinal);
    }

    [Fact]
    public void ActionItem_parser_requires_description_and_validates_optional_fields()
    {
        Assert.False(MeetingDetailsAddJsonParsers.TryParseActionItem(
            JsonDocument.Parse("""{}""").RootElement, out _, out var missing));
        Assert.Contains("description", missing, StringComparison.Ordinal);

        Assert.False(MeetingDetailsAddJsonParsers.TryParseActionItem(
            JsonDocument.Parse("""{"description":"ok","unknown":true}""").RootElement, out _, out var unknown));
        Assert.Contains("unknown", unknown, StringComparison.Ordinal);

        Assert.True(MeetingDetailsAddJsonParsers.TryParseActionItem(
            JsonDocument.Parse("""{"description":"Do it","dueDate":"2024-02-29"}""").RootElement, out var good, out _));
        Assert.Equal(new DateOnly(2024, 2, 29), good!.DueDate);

        Assert.False(MeetingDetailsAddJsonParsers.TryParseActionItem(
            JsonDocument.Parse("""{"description":"Do it","dueDate":"2024-02-29T00:00:00Z"}""").RootElement, out _, out var badDate));
        Assert.Contains("yyyy-MM-dd", badDate, StringComparison.Ordinal);
    }

    [Fact]
    public void ActionItem_owner_malformed_or_empty_uuid_uses_same_fixed_detail()
    {
        Assert.False(MeetingDetailsAddJsonParsers.TryParseActionItem(
            JsonDocument.Parse("""{"description":"Do it","ownerEmployeeId":"not-a-guid"}""").RootElement, out _, out var malformed));
        Assert.Equal(MeetingDetailsAggregateValidation.OwnerMustBeActiveDetail, malformed);

        Assert.False(MeetingDetailsAddJsonParsers.TryParseActionItem(
            JsonDocument.Parse("""{"description":"Do it","ownerEmployeeId":"00000000-0000-0000-0000-000000000000"}""").RootElement, out _, out var empty));
        Assert.Equal(MeetingDetailsAggregateValidation.OwnerMustBeActiveDetail, empty);
    }

    [Fact]
    public void ActionItem_owner_null_and_omitted_remain_allowed()
    {
        Assert.True(MeetingDetailsAddJsonParsers.TryParseActionItem(
            JsonDocument.Parse("""{"description":"No owner"}""").RootElement, out var omitted, out _));
        Assert.Null(omitted!.OwnerEmployeeId);

        Assert.True(MeetingDetailsAddJsonParsers.TryParseActionItem(
            JsonDocument.Parse("""{"description":"Null owner","ownerEmployeeId":null}""").RootElement, out var explicitNull, out _));
        Assert.Null(explicitNull!.OwnerEmployeeId);
    }

    [Fact]
    public void Non_object_body_is_rejected()
    {
        Assert.False(MeetingDetailsAddJsonParsers.TryParseNote(
            JsonDocument.Parse("""[]""").RootElement, out _, out var error));
        Assert.Contains("JSON object", error, StringComparison.Ordinal);
    }
}

public sealed class MeetingDetailsAggregateValidationTests
{
    [Fact]
    public void Collection_cap_boundary_99_100_101()
    {
        Assert.True(MeetingDetailsAggregateValidation.TryValidateCollectionCap(99, "discussionPoints", out _));
        Assert.False(MeetingDetailsAggregateValidation.TryValidateCollectionCap(100, "discussionPoints", out var atCap));
        Assert.Contains("100", atCap);
        Assert.False(MeetingDetailsAggregateValidation.TryValidateCollectionCap(101, "discussionPoints", out var overCap));
        Assert.Contains("discussionPoints", overCap, StringComparison.Ordinal);
    }

    [Fact]
    public void Aggregate_constructor_rejects_empty_identifiers()
    {
        var now = DateTimeOffset.UtcNow;
        var validId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        Assert.Throws<ArgumentException>(() => new MeetingDetailsAggregate(Guid.Empty, validId, now, now, validId));
        Assert.Throws<ArgumentException>(() => new MeetingDetailsAggregate(validId, Guid.Empty, now, now, validId));
        Assert.Throws<ArgumentException>(() => new MeetingDetailsAggregate(validId, validId, now, now, Guid.Empty));
    }

    [Fact]
    public void Child_constructors_require_a_nonempty_author()
    {
        var now = DateTimeOffset.UtcNow;
        var validId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        Assert.Throws<ArgumentException>(() => new MeetingNote(validId, validId, "content", Guid.Empty, 0, now));
        Assert.Throws<ArgumentException>(() => new MeetingDiscussionPoint(validId, validId, "content", Guid.Empty, 0, now));
        Assert.Throws<ArgumentException>(() => new MeetingDecision(validId, validId, "content", Guid.Empty, 0, now));
        Assert.Throws<ArgumentException>(() => new MeetingActionItem(validId, validId, "description", null, null, Guid.Empty, 0, now));
    }
}

public sealed class MeetingDetailsAuditSnapshotTests
{
    [Fact]
    public void Item_added_metadata_carries_calendar_entry_item_and_author()
    {
        var calendarEntryId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var meetingDetailsId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var itemId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var authorId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

        using var snapshot = MeetingDetailsAuditSnapshots.BuildItemAddedMetadata(
            calendarEntryId,
            meetingDetailsId,
            itemId,
            "DepartmentMeeting",
            MeetingDetailsItemKinds.Note,
            authorId);

        Assert.Equal(calendarEntryId, Guid.Parse(snapshot.RootElement.GetProperty("calendar_entry_id").GetString()!));
        Assert.Equal(meetingDetailsId, Guid.Parse(snapshot.RootElement.GetProperty("meeting_details_id").GetString()!));
        Assert.Equal(itemId, Guid.Parse(snapshot.RootElement.GetProperty("item_id").GetString()!));
        Assert.Equal("DepartmentMeeting", snapshot.RootElement.GetProperty("entry_type").GetString());
        Assert.Equal(MeetingDetailsItemKinds.Note, snapshot.RootElement.GetProperty("item_kind").GetString());
        Assert.Equal(authorId, Guid.Parse(snapshot.RootElement.GetProperty("author_employee_id").GetString()!));
    }
}
