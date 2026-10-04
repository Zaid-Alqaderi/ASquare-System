using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.EmploymentPortal.Domain;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.EmploymentPortal.UnitTests;

public sealed class EmploymentPortalFieldNormalizationTests
{
    [Fact]
    public void Work_email_is_trimmed_and_validated()
    {
        Assert.True(EmploymentPortalFieldNormalization.TryNormalizeWorkEmail(
            "  Ada@Example.COM ",
            out var email,
            out var error));
        Assert.Equal(string.Empty, error);
        Assert.Equal("Ada@Example.COM", email);
        Assert.Equal("ADA@EXAMPLE.COM", EmploymentPortalFieldNormalization.NormalizeWorkEmailKey(email));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    public void Work_email_rejects_invalid_values(string? value)
    {
        Assert.False(EmploymentPortalFieldNormalization.TryNormalizeWorkEmail(value, out _, out var error));
        Assert.NotEmpty(error);
    }

    [Theory]
    [InlineData("employee", RoleCodes.Employee)]
    [InlineData("HeadOfDepartment", RoleCodes.HeadOfDepartment)]
    [InlineData("ADMINISTRATION", RoleCodes.Administration)]
    [InlineData("ceo", RoleCodes.CEO)]
    public void Role_codes_are_canonicalized(string input, string expected)
    {
        Assert.True(EmploymentPortalFieldNormalization.TryNormalizeRoleCode(input, out var normalized, out _));
        Assert.Equal(expected, normalized);
    }

    [Fact]
    public void Operation_types_catalog_has_twelve_values()
    {
        Assert.Equal(12, EmploymentPortalOperationTypes.All.Count);
        Assert.Contains(EmploymentPortalOperationTypes.Reactivate, EmploymentPortalOperationTypes.All);
        Assert.Contains(EmploymentPortalOperationTypes.RevokeDepartment, EmploymentPortalOperationTypes.All);
        Assert.Contains(EmploymentPortalOperationTypes.UpdateEmployee, EmploymentPortalOperationTypes.All);
        Assert.Contains(EmploymentPortalOperationTypes.CeoHandover, EmploymentPortalOperationTypes.All);
    }
}
