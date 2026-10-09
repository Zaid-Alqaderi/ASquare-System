using A.Square.InternalSystem.Organization.Domain;

namespace A.Square.InternalSystem.EmploymentPortal.UnitTests;

public sealed class EmployeeUsernamePolicyTests
{
    [Theory]
    [InlineData("Ada Lovelace", "ada-lovelace")]
    [InlineData("  Messi   Younes  ", "messi-younes")]
    [InlineData("José García", "jose-garcia")]
    [InlineData("O'Brien", "o-brien")]
    [InlineData("用户", "employee")]
    [InlineData("", "employee")]
    public void Slugify_matches_expected_slug(string displayName, string expected)
    {
        Assert.Equal(expected, EmployeeUsernamePolicy.Slugify(displayName));
    }

    [Fact]
    public async Task ResolveUniqueAsync_appends_suffix_on_collision()
    {
        var taken = new HashSet<string> { "ada-lovelace", "ada-lovelace-2" };

        var username = await EmployeeUsernamePolicy.ResolveUniqueAsync(
            "Ada Lovelace",
            candidate => Task.FromResult(taken.Contains(candidate)));

        Assert.Equal("ada-lovelace-3", username);
    }

    [Fact]
    public async Task ResolveUniqueAsync_never_returns_a_reserved_word()
    {
        var username = await EmployeeUsernamePolicy.ResolveUniqueAsync(
            "Work",
            candidate => Task.FromResult(false));

        Assert.DoesNotContain(username, EmployeeUsernamePolicy.ReservedUsernames);
    }
}
