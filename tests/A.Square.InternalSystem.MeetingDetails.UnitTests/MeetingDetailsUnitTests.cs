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
    private static readonly Guid ItSolutionsId = WellKnownDepartmentIds.ItSolutions;
    private static readonly Guid CreatorId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid SuccessorId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid CommitteeId = FoundationReferenceDataIds.AdministrationCommitteeId;

    [Fact]
    public void DepartmentMeeting_manage_is_current_head_not_creator()
    {
        var formerHeadCreator = Context(
            CreatorId,
            roles: [new ActiveRoleGrant("Employee", null)]);
        var successorHead = Context(
            SuccessorId,
            activeDepartmentId: MarketingId,
            roles: [new ActiveRoleGrant("HeadOfDepartment", MarketingId)]);

        Assert.False(MeetingDetailsAuthorization.CanManage(
            formerHeadCreator,
            MeetingDetailsAuthorization.DepartmentMeeting,
            MarketingId,
            CreatorId));
        Assert.True(MeetingDetailsAuthorization.CanManage(
            successorHead,
            MeetingDetailsAuthorization.DepartmentMeeting,
            MarketingId,
            CreatorId));
        Assert.False(MeetingDetailsAuthorization.CanManage(
            successorHead,
            MeetingDetailsAuthorization.DepartmentMeeting,
            ItSolutionsId,
            CreatorId));
    }

    [Fact]
    public void ClientMeeting_manage_requires_creator_still_on_committee()
    {
        var creatorOnCommittee = Context(
            CreatorId,
            groups: [new ActiveOrganizationalGroup(CommitteeId, "ADMINISTRATION_COMMITTEE")]);
        var creatorOffCommittee = Context(CreatorId);
        var participant = Context(
            SuccessorId,
            groups: [new ActiveOrganizationalGroup(CommitteeId, "ADMINISTRATION_COMMITTEE")]);

        Assert.True(MeetingDetailsAuthorization.CanManage(
            creatorOnCommittee,
            MeetingDetailsAuthorization.ClientMeeting,
            null,
            CreatorId));
        Assert.False(MeetingDetailsAuthorization.CanManage(
            creatorOffCommittee,
            MeetingDetailsAuthorization.ClientMeeting,
            null,
            CreatorId));
        Assert.False(MeetingDetailsAuthorization.CanManage(
            participant,
            MeetingDetailsAuthorization.ClientMeeting,
            null,
            CreatorId));
    }

    [Fact]
    public void OnSiteMeeting_manage_is_ceo_or_global_administration()
    {
        var ceo = Context(CreatorId, roles: [new ActiveRoleGrant("CEO", null)]);
        var administration = Context(Guid.NewGuid(), roles: [new ActiveRoleGrant("Administration", null)]);
        var head = Context(
            SuccessorId,
            roles: [new ActiveRoleGrant("HeadOfDepartment", MarketingId)]);

        Assert.True(MeetingDetailsAuthorization.CanManage(
            ceo,
            MeetingDetailsAuthorization.OnSiteMeeting,
            null,
            CreatorId));
        Assert.True(MeetingDetailsAuthorization.CanManage(
            administration,
            MeetingDetailsAuthorization.OnSiteMeeting,
            null,
            CreatorId));
        Assert.False(MeetingDetailsAuthorization.CanManage(
            head,
            MeetingDetailsAuthorization.OnSiteMeeting,
            null,
            CreatorId));
    }

    [Theory]
    [InlineData(MeetingDetailsAuthorization.DepartmentMeeting)]
    [InlineData(MeetingDetailsAuthorization.ClientMeeting)]
    [InlineData(MeetingDetailsAuthorization.OnSiteMeeting)]
    public void Global_administration_can_manage_every_eligible_parent(string entryType)
    {
        var administration = Context(Guid.NewGuid(), roles: [new ActiveRoleGrant("Administration", null)]);

        Assert.True(MeetingDetailsAuthorization.CanManage(
            administration,
            entryType,
            MarketingId,
            CreatorId));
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

internal static class FoundationReferenceDataIds
{
    public static readonly Guid AdministrationCommitteeId = Guid.Parse("30000000-0000-0000-0000-000000000001");
}

public sealed class MeetingDetailsFieldNormalizationTests
{
    [Fact]
    public void Optional_four_char_only_whitespace_normalizes_to_null()
    {
        Assert.True(MeetingDetailsFieldNormalization.TryNormalizeOptionalFreeText(
            " \t\n\r",
            4000,
            "summary",
            out var normalized,
            out var error));
        Assert.Null(normalized);
        Assert.Null(error);
    }

    [Fact]
    public void Optional_nbsp_only_is_rejected()
    {
        Assert.False(MeetingDetailsFieldNormalization.TryNormalizeOptionalFreeText(
            "\u00A0\u00A0",
            4000,
            "summary",
            out _,
            out var error));
        Assert.Contains("meaningful", error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Meaningful_optional_text_is_preserved_with_interior_whitespace()
    {
        Assert.True(MeetingDetailsFieldNormalization.TryNormalizeOptionalFreeText(
            "  hello\tworld  ",
            4000,
            "summary",
            out var normalized,
            out var error));
        Assert.Equal("hello\tworld", normalized);
        Assert.Null(error);
    }

    [Theory]
    [InlineData("\u0000")]
    [InlineData("ok\u0001")]
    [InlineData("bell\u0007")]
    [InlineData("\u001Ftail")]
    public void Forbidden_control_characters_are_rejected(string value)
    {
        Assert.True(MeetingDetailsFieldNormalization.ContainsForbiddenControlCharacters(value));
        Assert.False(MeetingDetailsFieldNormalization.TryNormalizeOptionalFreeText(
            value,
            4000,
            "summary",
            out _,
            out var optionalError));
        Assert.Contains("control characters", optionalError, StringComparison.OrdinalIgnoreCase);
        Assert.False(MeetingDetailsFieldNormalization.TryNormalizeRequiredFreeText(
            value,
            2000,
            "content",
            out _,
            out var requiredError));
        Assert.Contains("control characters", requiredError, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("tab\tok")]
    [InlineData("lf\nok")]
    [InlineData("cr\rok")]
    [InlineData("mixed\t\n\rok")]
    public void Tab_lf_cr_control_characters_are_allowed(string value)
    {
        Assert.False(MeetingDetailsFieldNormalization.ContainsForbiddenControlCharacters(value));
        Assert.True(MeetingDetailsFieldNormalization.TryNormalizeOptionalFreeText(
            value,
            4000,
            "summary",
            out var normalized,
            out var error));
        Assert.Equal(value, normalized);
        Assert.Null(error);
    }
}

public sealed class MeetingDetailsParserTests
{
    [Fact]
    public void Create_parser_rejects_unknown_property()
    {
        using var document = JsonDocument.Parse("""{"summary":"ok","departmentId":"x"}""");
        Assert.False(MeetingDetailsCreateJsonParser.TryParse(document.RootElement, out _, out var error));
        Assert.Contains("departmentId", error, StringComparison.Ordinal);
    }

    [Fact]
    public void DueDate_accepts_iso_date_and_rejects_timestamp()
    {
        using var good = JsonDocument.Parse("""{"description":"Do it","dueDate":"2024-02-29"}""");
        Assert.True(MeetingDetailsCreateJsonParser.TryParseActionItems(
            JsonDocument.Parse("""[{"description":"Do it","dueDate":"2024-02-29"}]""").RootElement,
            out var items,
            out _));
        Assert.Equal(new DateOnly(2024, 2, 29), items![0].DueDate);

        Assert.False(MeetingDetailsCreateJsonParser.TryParseActionItems(
            JsonDocument.Parse("""[{"description":"Do it","dueDate":"2024-02-29T00:00:00Z"}]""").RootElement,
            out _,
            out var error));
        Assert.Contains("yyyy-MM-dd", error, StringComparison.Ordinal);
        _ = good;
    }

    [Fact]
    public void Owner_malformed_uuid_uses_same_fixed_detail()
    {
        Assert.False(MeetingDetailsCreateJsonParser.TryParseActionItems(
            JsonDocument.Parse("""[{"description":"Do it","ownerEmployeeId":"not-a-guid"}]""").RootElement,
            out _,
            out var error));
        Assert.Equal(MeetingDetailsAggregateValidation.OwnerMustBeActiveDetail, error);
    }

    [Fact]
    public void Owner_empty_uuid_uses_same_fixed_detail()
    {
        Assert.False(MeetingDetailsCreateJsonParser.TryParseActionItems(
            JsonDocument.Parse(
                """[{"description":"Do it","ownerEmployeeId":"00000000-0000-0000-0000-000000000000"}]""").RootElement,
            out _,
            out var error));
        Assert.Equal(MeetingDetailsAggregateValidation.OwnerMustBeActiveDetail, error);
    }

    [Fact]
    public void Owner_null_and_omitted_remain_allowed()
    {
        Assert.True(MeetingDetailsCreateJsonParser.TryParseActionItems(
            JsonDocument.Parse("""[{"description":"No owner"}]""").RootElement,
            out var omitted,
            out _));
        Assert.Null(omitted![0].OwnerEmployeeId);

        Assert.True(MeetingDetailsCreateJsonParser.TryParseActionItems(
            JsonDocument.Parse("""[{"description":"Null owner","ownerEmployeeId":null}]""").RootElement,
            out var explicitNull,
            out _));
        Assert.Null(explicitNull![0].OwnerEmployeeId);
    }

    [Fact]
    public void Patch_requires_rowVersion_and_editable_field()
    {
        Assert.False(MeetingDetailsPatchJsonParser.TryParse(
            JsonDocument.Parse("""{"summary":"x"}""").RootElement,
            out _,
            out var missingRowVersion));
        Assert.Contains("rowVersion", missingRowVersion, StringComparison.Ordinal);

        Assert.False(MeetingDetailsPatchJsonParser.TryParse(
            JsonDocument.Parse("""{"rowVersion":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"}""").RootElement,
            out _,
            out var missingEditable));
        Assert.Contains("editable", missingEditable, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Nested_allowlists_reject_unknown_displayOrder_and_id()
    {
        Assert.False(MeetingDetailsCreateJsonParser.TryParseDiscussionPoints(
            JsonDocument.Parse("""[{"content":"ok","displayOrder":1}]""").RootElement,
            out _,
            out var discussionOrderError));
        Assert.Contains("displayOrder", discussionOrderError, StringComparison.Ordinal);

        Assert.False(MeetingDetailsCreateJsonParser.TryParseDecisions(
            JsonDocument.Parse("""[{"content":"ok","id":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"}]""").RootElement,
            out _,
            out var decisionIdError));
        Assert.Contains("'id'", decisionIdError, StringComparison.Ordinal);

        Assert.False(MeetingDetailsCreateJsonParser.TryParseActionItems(
            JsonDocument.Parse("""[{"description":"ok","unknown":true}]""").RootElement,
            out _,
            out var actionUnknownError));
        Assert.Contains("unknown", actionUnknownError, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"rowVersion":"00000000-0000-0000-0000-000000000000","summary":"x"}""")]
    [InlineData("""{"rowVersion":"","summary":"x"}""")]
    public void Empty_or_blank_rowVersion_is_rejected(string json)
    {
        Assert.False(MeetingDetailsPatchJsonParser.TryParse(
            JsonDocument.Parse(json).RootElement,
            out _,
            out var error));
        Assert.Contains("nonempty UUID", error, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class MeetingDetailsAggregateValidationTests
{
    [Fact]
    public void Empty_aggregate_is_invalid_and_caps_boundary_99_100_101()
    {
        Assert.False(MeetingDetailsAggregateValidation.HasNonEmptyContent(null, null, 0, 0, 0));
        Assert.Equal(
            MeetingDetailsAggregateValidation.EmptyAggregateDetail,
            "Meeting details must contain at least one of summary, additional notes, discussion points, decisions, or action items.");
        Assert.True(MeetingDetailsAggregateValidation.HasNonEmptyContent("s", null, 0, 0, 0));
        Assert.True(MeetingDetailsAggregateValidation.HasNonEmptyContent(null, "n", 0, 0, 0));
        Assert.True(MeetingDetailsAggregateValidation.HasNonEmptyContent(null, null, 1, 0, 0));

        Assert.True(MeetingDetailsAggregateValidation.TryValidateCollectionCap(99, "discussionPoints", out _));
        Assert.True(MeetingDetailsAggregateValidation.TryValidateCollectionCap(100, "discussionPoints", out _));
        Assert.False(MeetingDetailsAggregateValidation.TryValidateCollectionCap(101, "discussionPoints", out var error));
        Assert.Contains("100", error);
        Assert.Contains("discussionPoints", error, StringComparison.Ordinal);
    }

    [Fact]
    public void Aggregate_constructor_rejects_empty_identifiers()
    {
        var now = DateTimeOffset.UtcNow;
        var validId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        Assert.Throws<ArgumentException>(() => new MeetingDetailsAggregate(
            Guid.Empty, validId, "s", null, validId, now, now, validId));
        Assert.Throws<ArgumentException>(() => new MeetingDetailsAggregate(
            validId, Guid.Empty, "s", null, validId, now, now, validId));
        Assert.Throws<ArgumentException>(() => new MeetingDetailsAggregate(
            validId, validId, "s", null, Guid.Empty, now, now, validId));
        Assert.Throws<ArgumentException>(() => new MeetingDetailsAggregate(
            validId, validId, "s", null, validId, now, now, Guid.Empty));
    }
}

public sealed class MeetingDetailsAuditSnapshotTests
{
    [Fact]
    public void Changed_fields_are_sorted_unique_and_state_metadata_excludes_raw_text()
    {
        using var snapshot = MeetingDetailsAuditSnapshots.BuildStateMetadata(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            "DepartmentMeeting",
            true,
            false,
            1,
            0,
            0,
            Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            ["action_items", "summary", "summary", "decisions"]);

        Assert.False(snapshot.RootElement.TryGetProperty("summary", out _));
        var changed = snapshot.RootElement.GetProperty("changed_fields").EnumerateArray()
            .Select(element => element.GetString())
            .ToArray();
        Assert.Equal(["action_items", "decisions", "summary"], changed);
    }
}
