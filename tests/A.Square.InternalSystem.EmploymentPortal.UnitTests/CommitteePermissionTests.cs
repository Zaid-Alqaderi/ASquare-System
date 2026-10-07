using System.Collections.Immutable;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.EmploymentPortal.Api;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.Organization.Application;

namespace A.Square.InternalSystem.EmploymentPortal.UnitTests;

public sealed class CommitteePermissionTests
{
    [Fact]
    public void Permission_catalog_codes_are_unique_known_and_carry_module_and_display_names()
    {
        var codes = PermissionCodes.All.Select(definition => definition.Code).ToArray();

        Assert.Equal(codes.Length, codes.Distinct(StringComparer.Ordinal).Count());
        Assert.All(PermissionCodes.All, definition =>
        {
            Assert.True(PermissionCodes.IsKnown(definition.Code));
            Assert.False(string.IsNullOrWhiteSpace(definition.Module));
            Assert.False(string.IsNullOrWhiteSpace(definition.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
        });
        Assert.False(PermissionCodes.IsKnown("Cms.edit"));
        Assert.False(PermissionCodes.IsKnown("Unknown.Permission"));
    }

    [Fact]
    public void Has_permission_requires_active_status_and_exact_code()
    {
        var active = Context("Active", PermissionCodes.Cms.Edit);
        var deactivated = Context("Deactivated", PermissionCodes.Cms.Edit);

        Assert.True(active.HasPermission(PermissionCodes.Cms.Edit));
        Assert.False(active.HasPermission(PermissionCodes.Cms.Publish));
        Assert.False(active.HasPermission("cms.edit"));
        Assert.False(deactivated.HasPermission(PermissionCodes.Cms.Edit));
        Assert.False(Context("Active").HasPermission(PermissionCodes.Cms.Edit));
    }

    [Theory]
    [InlineData("Management Committee", "MANAGEMENT_COMMITTEE")]
    [InlineData("  ops  ", "OPS")]
    [InlineData("1ABC", "COMMITTEE_1ABC")]
    [InlineData("###", "COMMITTEE")]
    [InlineData("A", "AX")]
    public void Committee_code_is_generated_from_display_name(string displayName, string expected)
    {
        Assert.Equal(expected, CommitteeInputValidation.BuildCodeBase(displayName));
    }

    [Fact]
    public void Committee_code_candidate_appends_disambiguator_and_stays_in_range()
    {
        Assert.Equal("MGMT", CommitteeInputValidation.BuildCodeCandidate("MGMT", 0));
        Assert.Equal("MGMT_2", CommitteeInputValidation.BuildCodeCandidate("MGMT", 2));

        var longBase = new string('A', CommitteeInputValidation.CodeMaxLength);
        var candidate = CommitteeInputValidation.BuildCodeCandidate(longBase, 3);
        Assert.True(candidate.Length <= CommitteeInputValidation.CodeMaxLength);
        Assert.EndsWith("_3", candidate);
    }

    [Fact]
    public void Display_name_and_description_limits_are_enforced()
    {
        Assert.True(CommitteeInputValidation.TryNormalizeDisplayName(" Management ", out var name, out _));
        Assert.Equal("Management", name);
        Assert.False(CommitteeInputValidation.TryNormalizeDisplayName("", out _, out _));
        Assert.False(CommitteeInputValidation.TryNormalizeDisplayName(new string('x', 201), out _, out _));
        Assert.False(CommitteeInputValidation.TryNormalizeDisplayName("bad\u0001name", out _, out _));

        Assert.True(CommitteeInputValidation.TryNormalizeDescription("  ", out var empty, out _));
        Assert.Null(empty);
        Assert.True(CommitteeInputValidation.TryNormalizeDescription("line one\nline two", out var multi, out _));
        Assert.Equal("line one\nline two", multi);
        Assert.False(CommitteeInputValidation.TryNormalizeDescription(new string('x', 2001), out _, out _));
    }

    [Fact]
    public void Permission_codes_are_deduplicated_sorted_and_must_be_known()
    {
        Assert.True(CommitteeInputValidation.TryNormalizePermissionCodes(
            [PermissionCodes.Vendors.View, PermissionCodes.Cms.Edit, PermissionCodes.Vendors.View],
            out var codes,
            out _));
        Assert.Equal([PermissionCodes.Cms.Edit, PermissionCodes.Vendors.View], codes);

        Assert.False(CommitteeInputValidation.TryNormalizePermissionCodes(["Not.A.Permission"], out _, out var error));
        Assert.NotEmpty(error);
    }

    [Fact]
    public void Create_body_parser_accepts_allowlisted_fields_and_rejects_unknown_ones()
    {
        using var valid = JsonDocument.Parse(
            """{"displayName":"Management","description":null,"permissionCodes":["Cms.Edit"]}""");
        Assert.True(EmploymentPortalCommitteeBodyJsonParser.TryParseCreate(valid.RootElement, out var command, out _));
        Assert.Equal("Management", command!.DisplayName);
        Assert.Equal([PermissionCodes.Cms.Edit], command.PermissionCodes);

        using var extra = JsonDocument.Parse(
            """{"code":"MGMT","displayName":"Management","permissionCodes":[]}""");
        Assert.False(EmploymentPortalCommitteeBodyJsonParser.TryParseCreate(extra.RootElement, out _, out _));

        using var nonStringPermission = JsonDocument.Parse(
            """{"displayName":"Management","permissionCodes":[42]}""");
        Assert.False(EmploymentPortalCommitteeBodyJsonParser.TryParseCreate(nonStringPermission.RootElement, out _, out _));
    }

    [Fact]
    public void Permissions_and_member_bodies_require_their_fields()
    {
        var rowVersion = Guid.NewGuid();
        using var permissions = JsonDocument.Parse(
            $$"""{"rowVersion":"{{rowVersion}}","permissionCodes":["Vendors.Open"]}""");
        Assert.True(EmploymentPortalCommitteeBodyJsonParser.TryParsePermissions(
            permissions.RootElement,
            out var command,
            out _));
        Assert.Equal(rowVersion, command!.RowVersion);

        using var missingRowVersion = JsonDocument.Parse("""{"permissionCodes":[]}""");
        Assert.False(EmploymentPortalCommitteeBodyJsonParser.TryParsePermissions(missingRowVersion.RootElement, out _, out _));

        var employeeId = Guid.NewGuid();
        using var add = JsonDocument.Parse($$"""{"employeeId":"{{employeeId}}","reason":"Joins"}""");
        Assert.True(EmploymentPortalCommitteeBodyJsonParser.TryParseMemberAdd(add.RootElement, out var parsedId, out var reason, out _));
        Assert.Equal(employeeId, parsedId);
        Assert.Equal("Joins", reason);

        using var revokeWithoutReason = JsonDocument.Parse("{}");
        Assert.False(EmploymentPortalCommitteeBodyJsonParser.TryParseMemberRevoke(revokeWithoutReason.RootElement, out _, out _));
    }

    [Fact]
    public void Employees_view_grants_portal_read_but_not_ceo_mutation_authority()
    {
        var viewer = Context("Active", PermissionCodes.Employees.View);
        var ceo = new CurrentEmployeeAuthorizationContext(
            Guid.NewGuid(),
            "Active",
            null,
            [new ActiveRoleGrant(RoleCodes.CEO, null)],
            []);

        Assert.True(EmploymentPortalAuthorization.CanView(viewer));
        Assert.False(EmploymentPortalAuthorization.IsActiveCeo(viewer));
        Assert.True(EmploymentPortalAuthorization.CanView(ceo));
        Assert.False(EmploymentPortalAuthorization.CanView(Context("Active")));
    }

    [Fact]
    public void Employee_breakdown_unions_active_committee_and_member_grants_only()
    {
        EmployeeCommitteeAccessDto Access(bool isActive, string[] committeeCodes, string[] memberCodes) =>
            new(
                Guid.NewGuid(),
                "C",
                "Committee",
                isActive,
                false,
                Guid.NewGuid(),
                Guid.NewGuid(),
                DateTimeOffset.UtcNow,
                committeeCodes,
                memberCodes);

        var effective = EmployeePermissionBreakdown.EffectiveCodes(
        [
            Access(true, [PermissionCodes.Vendors.View, PermissionCodes.Cms.Edit], [PermissionCodes.Cms.Publish]),
            Access(true, [PermissionCodes.Cms.Edit], []),
            Access(false, [PermissionCodes.Tasks.ViewAll], [PermissionCodes.Files.ManageAll]),
        ]);

        Assert.Equal(
            [PermissionCodes.Cms.Edit, PermissionCodes.Cms.Publish, PermissionCodes.Vendors.View],
            effective);
        Assert.Empty(EmployeePermissionBreakdown.EffectiveCodes([]));
    }

    private static CurrentEmployeeAuthorizationContext Context(string status, params string[] permissions) =>
        new(Guid.NewGuid(), status, null, [new ActiveRoleGrant(RoleCodes.Employee, null)], [])
        {
            Permissions = [.. permissions],
        };
}
