using System.Collections.Immutable;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Profiles.Api;
using A.Square.InternalSystem.Profiles.Application;

namespace A.Square.InternalSystem.Profiles.UnitTests;

public sealed class ProfilePatchJsonParserTests
{
    [Fact]
    public void TryParse_accepts_editable_fields_with_row_version()
    {
        using var document = JsonDocument.Parse(
            """{"professionalBiography":"Hello","workPhone":"+15551234","rowVersion":"11111111-1111-1111-1111-111111111111"}""");
        Assert.True(ProfilePatchJsonParser.TryParse(document.RootElement, out var patch, out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal(OptionalPatchValueKind.String, patch!.ProfessionalBiography.Kind);
        Assert.Equal("Hello", patch.ProfessionalBiography.Value);
        Assert.Equal(OptionalPatchValueKind.String, patch.WorkPhone.Kind);
        Assert.Equal("+15551234", patch.WorkPhone.Value);
        Assert.Equal(Guid.Parse("11111111-1111-1111-1111-111111111111"), patch.RowVersion);
    }

    [Fact]
    public void TryParse_treats_explicit_null_as_clear_and_omitted_as_omitted()
    {
        using var document = JsonDocument.Parse(
            """{"professionalBiography":null,"rowVersion":"11111111-1111-1111-1111-111111111111"}""");
        Assert.True(ProfilePatchJsonParser.TryParse(document.RootElement, out var patch, out _));
        Assert.Equal(OptionalPatchValueKind.Null, patch!.ProfessionalBiography.Kind);
        Assert.Equal(OptionalPatchValueKind.Omitted, patch.WorkPhone.Kind);
    }

    [Theory]
    [InlineData("""{}""", "rowVersion is required")]
    [InlineData("""{"rowVersion":"11111111-1111-1111-1111-111111111111"}""", "At least one editable")]
    [InlineData("""{"professionalBiography":"x"}""", "rowVersion is required")]
    [InlineData("""{"professionalBiography":"x","rowVersion":null}""", "non-null")]
    [InlineData("""{"professionalBiography":"x","rowVersion":""}""", "well-formed")]
    [InlineData("""{"professionalBiography":"x","rowVersion":"not-a-uuid"}""", "well-formed")]
    [InlineData("""{"professionalBiography":"x","rowVersion":"00000000-0000-0000-0000-000000000000"}""", "empty UUID")]
    [InlineData("""{"professionalBiography":"x","rowVersion":"11111111-1111-1111-1111-111111111111","displayName":"Nope"}""", "Unknown")]
    [InlineData("""{"professionalBiography":"x","rowVersion":"11111111-1111-1111-1111-111111111111","employeeNumber":"E1"}""", "Unknown")]
    [InlineData("""{"professionalBiography":1,"rowVersion":"11111111-1111-1111-1111-111111111111"}""", "string or null")]
    [InlineData("""[]""", "JSON object")]
    public void TryParse_rejects_invalid_request_shapes(string json, string expectedFragment)
    {
        using var document = JsonDocument.Parse(json);
        Assert.False(ProfilePatchJsonParser.TryParse(document.RootElement, out var patch, out var error));
        Assert.Null(patch);
        Assert.Contains(expectedFragment, error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("""{"professionalBiography":"a","professionalBiography":"b","rowVersion":"11111111-1111-1111-1111-111111111111"}""", "Duplicate")]
    [InlineData("""{"workPhone":"+15551234567","workPhone":"+15557654321","rowVersion":"11111111-1111-1111-1111-111111111111"}""", "Duplicate")]
    [InlineData("""{"professionalBiography":"x","rowVersion":"11111111-1111-1111-1111-111111111111","rowVersion":"22222222-2222-2222-2222-222222222222"}""", "Duplicate")]
    [InlineData("""{"WorkPhone":"+15551234567","rowVersion":"11111111-1111-1111-1111-111111111111"}""", "Unknown")]
    [InlineData("""{"displayName":"a","displayName":"b","rowVersion":"11111111-1111-1111-1111-111111111111"}""", "Unknown")]
    [InlineData("""{"employeeNumber":"E1","employeeNumber":"E2","professionalBiography":"x","rowVersion":"11111111-1111-1111-1111-111111111111"}""", "Unknown")]
    public void TryParse_rejects_duplicate_and_case_variant_properties(string json, string expectedFragment)
    {
        using var document = JsonDocument.Parse(json);
        Assert.False(ProfilePatchJsonParser.TryParse(document.RootElement, out var patch, out var error));
        Assert.Null(patch);
        Assert.Contains(expectedFragment, error, StringComparison.OrdinalIgnoreCase);
    }
}

public sealed class ProfileAuthorizationTests
{
    [Fact]
    public void IsCeo_requires_exact_CEO_role_code()
    {
        Assert.True(ProfileAuthorization.IsCeo(Context(roles: [new ActiveRoleGrant("CEO", null)])));
        Assert.False(ProfileAuthorization.IsCeo(Context(roles: [new ActiveRoleGrant("Administration", null)])));
        Assert.False(ProfileAuthorization.IsCeo(Context(roles: [new ActiveRoleGrant("ceo", null)])));
        Assert.False(ProfileAuthorization.IsCeo(Context(roles: [])));
    }

    [Fact]
    public void CanEditProfile_allows_self_or_CEO_only()
    {
        var selfId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var otherId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var self = Context(selfId, [new ActiveRoleGrant("Employee", null)]);
        var ceo = Context(selfId, [new ActiveRoleGrant("CEO", null)]);

        Assert.True(ProfileAuthorization.CanEditProfile(self, selfId));
        Assert.False(ProfileAuthorization.CanEditProfile(self, otherId));
        Assert.True(ProfileAuthorization.CanEditProfile(ceo, otherId));
    }

    private static CurrentEmployeeAuthorizationContext Context(
        Guid? employeeId = null,
        ImmutableArray<ActiveRoleGrant>? roles = null) =>
        new(
            employeeId ?? Guid.NewGuid(),
            EmploymentStatus: "Active",
            ActiveDepartmentId: null,
            Roles: roles ?? [],
            OrganizationalGroups: []);
}
