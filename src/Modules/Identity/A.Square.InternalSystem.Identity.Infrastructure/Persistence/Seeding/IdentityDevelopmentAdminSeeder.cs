using System.Security.Cryptography;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Mfa;
using A.Square.InternalSystem.Organization.Application.Provisioning;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development-only admin with a fixed password and TOTP secret so local login works end-to-end. The employee,
/// Administration role and identity link come from Organization's <see cref="IEmployeeProvisioningService"/>
/// (D-028: Identity never writes Organization tables); Identity adds the credential and MFA method.
/// </summary>
public sealed class IdentityDevelopmentAdminSeeder(
    IInternalSystemDbSession dbContext,
    IEmployeeProvisioningService organization,
    IPasswordHasher passwordHasher,
    IMfaSecretProtector protector,
    ITotpProvider totp,
    TimeProvider timeProvider,
    ILogger<IdentityDevelopmentAdminSeeder> logger)
{
    public static readonly Guid AdminEmployeeId = Guid.Parse("40000000-0000-0000-0000-0000000000A1");
    public const string AdminEmail = "admin@a-square.org";
    public const string AdminPassword = "AdminPass1234!";
    /// <summary>Standard RFC test secret (Base32). Add to any authenticator app.</summary>
    public const string TotpSecretBase32 = "JBSWY3DPEHPK3PXP";

    private static readonly Guid OrgRoleAssignmentId = Guid.Parse("46000000-0000-0000-0000-0000000000A1");
    private static readonly Guid IdentityLinkId = Guid.Parse("45000000-0000-0000-0000-0000000000A1");
    private static readonly Guid MfaMethodId = Guid.Parse("47000000-0000-0000-0000-0000000000A1");

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var secretBytes = Base32Decode(TotpSecretBase32);
        var formatted = totp.FormatSecret(secretBytes);
        if (!string.Equals(formatted, TotpSecretBase32, StringComparison.Ordinal))
        {
            // Keep the documented constant; FormatSecret may omit padding.
            logger.LogInformation(
                "Development admin TOTP secret Base32={Secret} (formatter produced {Formatted})",
                TotpSecretBase32,
                formatted);
        }

        await organization.EnsureActiveEmployeeAsync(
            new EnsureActiveEmployeeRequest(
                AdminEmployeeId,
                "DEV-ADMIN-001",
                "Admin User",
                AdminEmail,
                RoleCodes.Administration,
                OrgRoleAssignmentId,
                "Development admin seed"),
            cancellationToken);
        await organization.EnsureIdentityLinkAsync(
            new EnsureIdentityLinkRequest(
                AdminEmployeeId,
                IdentityLinkId,
                HumanAccess.TemporaryProvider,
                AdminEmployeeId.ToString()),
            cancellationToken);

        await EnsureCredentialAndMfaAsync(now, secretBytes, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogWarning(
            "Development admin ready: email={Email} password={Password} totpSecret={TotpSecret}",
            AdminEmail,
            AdminPassword,
            TotpSecretBase32);
    }

    private async Task EnsureCredentialAndMfaAsync(
        DateTimeOffset now,
        byte[] secretBytes,
        CancellationToken cancellationToken)
    {
        var credential = await dbContext.Set<EmployeeCredential>()
            .SingleOrDefaultAsync(row => row.EmployeeId == AdminEmployeeId && row.RevokedAt == null, cancellationToken);
        if (credential is null)
        {
            dbContext.Set<EmployeeCredential>().Add(
                IdentityEmployeeFactory.CreateCredential(
                    AdminEmployeeId,
                    passwordHasher.Hash(AdminPassword),
                    now,
                    mfaEnabled: true));
        }
        else
        {
            credential.PasswordHash = passwordHasher.Hash(AdminPassword);
            credential.MfaEnabled = true;
            credential.UpdatedAt = now;
        }

        var method = await dbContext.Set<MfaMethod>().SingleOrDefaultAsync(
            row => row.EmployeeId == AdminEmployeeId
                && row.IsVerified
                && row.DisabledAt == null,
            cancellationToken);
        if (method is null)
        {
            dbContext.Set<MfaMethod>().Add(new MfaMethod
            {
                Id = MfaMethodId,
                EmployeeId = AdminEmployeeId,
                MethodType = MfaMethodType.Totp,
                ProtectedSecret = protector.Protect(secretBytes),
                IsVerified = true,
                CreatedAt = now,
                VerifiedAt = now,
            });
        }
        else if (!HoldsSecret(method.ProtectedSecret, secretBytes))
        {
            // The stored secret was protected by a Data Protection key ring this Host cannot read (or is a different
            // secret). Without this repair the documented TOTP secret would silently stop working.
            logger.LogWarning("Development admin TOTP secret could not be read back; re-protecting it with the current key ring.");
            method.ProtectedSecret = protector.Protect(secretBytes);
        }
    }

    private bool HoldsSecret(string protectedSecret, byte[] expected)
    {
        try
        {
            return protector.Unprotect(protectedSecret).AsSpan().SequenceEqual(expected);
        }
        catch (CryptographicException)
        {
            return false;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static byte[] Base32Decode(string input)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var cleaned = input.Trim().TrimEnd('=').ToUpperInvariant();
        var output = new List<byte>(cleaned.Length * 5 / 8);
        var buffer = 0;
        var bitsLeft = 0;
        foreach (var ch in cleaned)
        {
            var value = alphabet.IndexOf(ch);
            if (value < 0)
            {
                throw new InvalidOperationException($"Invalid Base32 character '{ch}'.");
            }

            buffer = (buffer << 5) | value;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                output.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
                bitsLeft -= 8;
            }
        }

        return output.ToArray();
    }
}
