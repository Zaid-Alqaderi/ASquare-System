using System.Text.Json;
using A.Square.InternalSystem.EmploymentPortal.Api;
using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.EmploymentPortal.UnitTests;

public sealed class EmploymentPortalJsonParserTests
{
    private const string RowVersion = "11111111-1111-1111-1111-111111111111";

    [Fact]
    public void Create_accepts_allowlisted_body()
    {
        using var json = JsonDocument.Parse(
            """
            {
              "displayName":"  Ada Lovelace ",
              "workEmail":" ada@example.test ",
              "hiredAt":"2026-01-15T10:00:00Z",
              "jobTitle":" Engineer ",
              "departmentId":"10000000-0000-0000-0000-000000000001",
              "initialRoleAssignments":[{"roleCode":"Employee"}],
              "reason":" Onboarding "
            }
            """);

        Assert.True(EmploymentPortalBodyJsonParser.TryParseCreate(json.RootElement, out var document, out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal("Ada Lovelace", document!.DisplayName);
        Assert.Equal("ada@example.test", document.WorkEmail);
        Assert.Equal("Engineer", document.JobTitle);
        Assert.Equal(FoundationReferenceData.Departments.ItSolutionsId, document.DepartmentId);
        Assert.Equal("Onboarding", document.Reason);
    }

    [Theory]
    [InlineData("""{"displayName":"Ada","workEmail":"a@b.c","hiredAt":"2026-01-01T00:00:00Z","jobTitle":"Eng","initialRoleAssignments":[{"roleCode":"Employee"}],"reason":"x","unexpected":1}""")]
    [InlineData("""{"displayName":"Ada","workEmail":"a@b.c","hiredAt":"2026-01-01T00:00:00Z","jobTitle":"Eng","initialRoleAssignments":[{"roleCode":"Employee"}],"Reason":"x","reason":"y"}""")]
    public void Create_rejects_unknown_or_duplicate_properties(string raw)
    {
        using var json = JsonDocument.Parse(raw);
        Assert.False(EmploymentPortalBodyJsonParser.TryParseCreate(json.RootElement, out var document, out var error));
        Assert.Null(document);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void Create_rejects_employee_number_property()
    {
        using var json = JsonDocument.Parse(
            """
            {
              "employeeNumber":"HACK-1",
              "displayName":"Ada",
              "workEmail":"a@b.c",
              "hiredAt":"2026-01-01T00:00:00Z",
              "jobTitle":"Eng",
              "initialRoleAssignments":[{"roleCode":"Employee"}],
              "reason":"x"
            }
            """);

        Assert.False(EmploymentPortalBodyJsonParser.TryParseCreate(json.RootElement, out var document, out var error));
        Assert.Null(document);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void Lifecycle_requires_row_version_and_reason()
    {
        using var json = JsonDocument.Parse(
            $$"""{"rowVersion":"{{RowVersion}}","reason":" Activate "}""");

        Assert.True(EmploymentPortalBodyJsonParser.TryParseLifecycle(json.RootElement, out var document, out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal(Guid.Parse(RowVersion), document!.RowVersion);
        Assert.Equal("Activate", document.Reason);
    }

    [Fact]
    public void Patch_rejects_employee_number_property()
    {
        using var json = JsonDocument.Parse(
            $$"""
            {
              "rowVersion":"{{RowVersion}}",
              "displayName":"Ada",
              "employeeNumber":"E-LOCKED",
              "reason":"Cannot change number"
            }
            """);

        Assert.False(EmploymentPortalBodyJsonParser.TryParsePatch(json.RootElement, out var document, out var error));
        Assert.Null(document);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void Patch_accepts_name_and_email()
    {
        using var json = JsonDocument.Parse(
            $$"""
            {
              "rowVersion":"{{RowVersion}}",
              "displayName":" Ada ",
              "workEmail":" ada@example.test ",
              "reason":" Update "
            }
            """);

        Assert.True(EmploymentPortalBodyJsonParser.TryParsePatch(json.RootElement, out var document, out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal("Ada", document!.DisplayName);
        Assert.Equal("ada@example.test", document.WorkEmail);
    }
}
