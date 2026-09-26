using System.Net.Mail;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Identity.Application;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

/// <summary>
/// The CEO account's credentials, read from secrets (environment variables, user secrets or a secret store) under
/// <c>Identity:CeoBootstrap</c>, e.g. <c>Identity__CeoBootstrap__Password</c>. Nothing here is committed.
/// </summary>
public sealed class CeoBootstrapOptions
{
    public const string SectionName = "Identity:CeoBootstrap";

    /// <summary>Off by default: the Host provisions nothing unless this is explicitly set.</summary>
    public bool Enabled { get; set; }

    public string? Email { get; set; }

    public string? DisplayName { get; set; }

    public string? EmployeeNumber { get; set; }

    public string? Password { get; set; }

    /// <summary>Base32 TOTP secret the CEO adds to an authenticator app (see <c>scripts/ceo-totp.sh</c>).</summary>
    public string? TotpSecret { get; set; }

    /// <summary>
    /// When true the secrets overwrite an existing CEO password and TOTP secret on every start. Off by default so a
    /// password the CEO changed is not reverted; turn on only to rotate from the secret store or recover.
    /// </summary>
    public bool Resync { get; set; }
}

public interface ICeoBootstrap
{
    Task RunAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Provisions the CEO from <see cref="CeoBootstrapOptions"/> at Host startup, in every environment. Fails closed:
/// when enabled with missing or weak values it throws, so a half-configured CEO never starts silently.
/// </summary>
public sealed class CeoBootstrap(
    IOptions<CeoBootstrapOptions> options,
    MfaAccountProvisioner provisioner,
    ILogger<CeoBootstrap> logger) : ICeoBootstrap
{
    /// <summary>Minimum Base32 length: 16 characters is 80 bits, the size of a standard authenticator secret.</summary>
    public const int MinimumTotpSecretLength = 16;

    // Fixed ids keep the bootstrap idempotent: the same secrets always address the same rows.
    public static readonly Guid CeoEmployeeId = Guid.Parse("40000000-0000-0000-0000-0000000000C1");
    private static readonly Guid RoleAssignmentId = Guid.Parse("46000000-0000-0000-0000-0000000000C1");
    private static readonly Guid IdentityLinkId = Guid.Parse("45000000-0000-0000-0000-0000000000C1");
    private static readonly Guid MfaMethodId = Guid.Parse("47000000-0000-0000-0000-0000000000C1");

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            return;
        }

        var problems = Validate(settings);
        if (problems.Count > 0)
        {
            // Names only, never values: the message ends up in logs.
            throw new InvalidOperationException(
                $"CEO bootstrap is enabled but {CeoBootstrapOptions.SectionName} is invalid: {string.Join("; ", problems)}.");
        }

        var email = settings.Email!.Trim();
        await provisioner.EnsureAsync(
            new MfaAccount(
                CeoEmployeeId,
                string.IsNullOrWhiteSpace(settings.EmployeeNumber) ? "CEO-001" : settings.EmployeeNumber.Trim(),
                string.IsNullOrWhiteSpace(settings.DisplayName) ? "Chief Executive" : settings.DisplayName.Trim(),
                email,
                RoleCodes.CEO,
                settings.Password!,
                settings.TotpSecret!.Trim(),
                RoleAssignmentId,
                IdentityLinkId,
                MfaMethodId,
                "CEO bootstrap from secrets"),
            settings.Resync,
            cancellationToken);

        logger.LogInformation("CEO account provisioned from secrets for {Email} (resync={Resync}).", email, settings.Resync);
    }

    public static IReadOnlyList<string> Validate(CeoBootstrapOptions settings)
    {
        var problems = new List<string>();
        if (!IsEmail(settings.Email))
        {
            problems.Add("Email must be a valid address");
        }

        if (!IdentityPasswordRules.IsValid(settings.Password))
        {
            problems.Add($"Password must be at least {IdentityPasswordRules.MinimumLength} characters");
        }

        var secret = settings.TotpSecret?.Trim().TrimEnd('=');
        if (secret is null
            || secret.Length < MinimumTotpSecretLength
            || !Base32.TryDecode(secret, out _))
        {
            problems.Add($"TotpSecret must be Base32 with at least {MinimumTotpSecretLength} characters");
        }

        return problems;
    }

    private static bool IsEmail(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && MailAddress.TryCreate(value.Trim(), out var address)
        && string.Equals(address.Address, value.Trim(), StringComparison.Ordinal);
}
