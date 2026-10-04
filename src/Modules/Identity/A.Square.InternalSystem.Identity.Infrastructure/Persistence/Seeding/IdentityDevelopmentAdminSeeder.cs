using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Identity.Infrastructure.Security;
using Microsoft.Extensions.Logging;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development-only admin with a fixed password and TOTP secret so local login works end-to-end. Only the Host's
/// Development seeding calls this; real accounts such as the CEO come from secrets (see <see cref="CeoBootstrap"/>).
/// </summary>
public sealed class IdentityDevelopmentAdminSeeder(
    MfaAccountProvisioner provisioner,
    ILogger<IdentityDevelopmentAdminSeeder> logger)
{
    public static readonly Guid AdminEmployeeId = Guid.Parse("40000000-0000-0000-0000-0000000000A1");
    public const string AdminEmail = "admin@a-square.org";
    public const string AdminPassword = "AdminPass1234!";
    /// <summary>Standard RFC test secret (Base32). Add to any authenticator app.</summary>
    public const string TotpSecretBase32 = "JBSWY3DPEHPK3PXP";

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await provisioner.EnsureAsync(
            new MfaAccount(
                AdminEmployeeId,
                "DEV-ADMIN-001",
                "Admin User",
                AdminEmail,
                RoleCodes.Administration,
                AdminPassword,
                TotpSecretBase32,
                RoleAssignmentId: Guid.Parse("46000000-0000-0000-0000-0000000000A1"),
                IdentityLinkId: Guid.Parse("45000000-0000-0000-0000-0000000000A1"),
                MfaMethodId: Guid.Parse("47000000-0000-0000-0000-0000000000A1"),
                Reason: "Development admin seed"),
            overwriteExisting: true,
            cancellationToken);

        logger.LogWarning(
            "Development admin ready: email={Email} password={Password} totpSecret={TotpSecret}",
            AdminEmail,
            AdminPassword,
            TotpSecretBase32);
    }
}
