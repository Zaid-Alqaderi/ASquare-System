using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Identity.Infrastructure.Security;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.FunctionalTests;

public sealed class CeoBootstrapValidationTests
{
    private static CeoBootstrapOptions Valid() => new()
    {
        Enabled = true,
        Email = "ceo@example.org",
        Password = "a-long-enough-password",
        TotpSecret = "KRUGKIDROVUWG2ZAMJZG653O",
    };

    [Fact]
    public void Complete_configuration_is_valid() => Assert.Empty(CeoBootstrap.Validate(Valid()));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("Name <ceo@example.org>")]
    public void Invalid_email_is_rejected(string? email)
    {
        var options = Valid();
        options.Email = email;
        Assert.Contains(CeoBootstrap.Validate(options), problem => problem.StartsWith("Email", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("short")]
    [InlineData("elevenchars")]
    public void Short_password_is_rejected(string? password)
    {
        var options = Valid();
        options.Password = password;
        Assert.Contains(CeoBootstrap.Validate(options), problem => problem.StartsWith("Password", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("SHORT")]
    [InlineData("KRUGKIDROVUWG2Z1MJZG653O")] // '1' is not Base32
    public void Weak_or_malformed_totp_secret_is_rejected(string? secret)
    {
        var options = Valid();
        options.TotpSecret = secret;
        Assert.Contains(CeoBootstrap.Validate(options), problem => problem.StartsWith("TotpSecret", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Disabled_bootstrap_does_nothing_even_when_values_are_missing()
    {
        var bootstrap = new CeoBootstrap(
            Options.Create(new CeoBootstrapOptions { Enabled = false }),
            provisioner: null!,
            NullLogger<CeoBootstrap>.Instance);

        await bootstrap.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Enabled_bootstrap_with_invalid_values_fails_closed_without_leaking_secrets()
    {
        var options = Valid();
        options.Password = "short-pw";
        var bootstrap = new CeoBootstrap(Options.Create(options), provisioner: null!, NullLogger<CeoBootstrap>.Instance);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => bootstrap.RunAsync(TestContext.Current.CancellationToken));

        Assert.DoesNotContain("short-pw", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(options.TotpSecret!, error.Message, StringComparison.Ordinal);
    }
}
