using System.Security.Cryptography;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Mfa;
using A.Square.InternalSystem.Organization.Application.Provisioning;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace A.Square.InternalSystem.Identity.Infrastructure.Security;

/// <summary>An account provisioned already MFA-enrolled: the password and TOTP secret are supplied, not enrolled.</summary>
public sealed record MfaAccount(
    Guid EmployeeId,
    string EmployeeNumber,
    string DisplayName,
    string Email,
    string RoleCode,
    string Password,
    string TotpSecretBase32,
    Guid RoleAssignmentId,
    Guid IdentityLinkId,
    Guid MfaMethodId,
    string Reason)
{
    public Guid? RoleScopeDepartmentId { get; init; }
    public Guid? DepartmentMembershipId { get; init; }
    public Guid? DepartmentId { get; init; }
    public IReadOnlyList<AdditionalEmployeeRoleAssignment> AdditionalRoleAssignments { get; init; } = [];
}

/// <summary>
/// Creates an employee with a password and a verified TOTP method. The employee, role and identity link come from
/// Organization's <see cref="IEmployeeProvisioningService"/> (D-028: Identity never writes Organization tables);
/// Identity adds the credential and MFA method. Never logs the password or the secret.
/// </summary>
public sealed class MfaAccountProvisioner(
    IInternalSystemDbSession dbContext,
    IEmployeeProvisioningService organization,
    IPasswordHasher passwordHasher,
    IMfaSecretProtector protector,
    TimeProvider timeProvider,
    ILogger<MfaAccountProvisioner> logger)
{
    /// <summary>
    /// Idempotent. Missing rows are created. Existing credential and MFA rows are left alone unless
    /// <paramref name="overwriteExisting"/> is set, so a password or authenticator the account holder changed is never
    /// silently reverted.
    /// </summary>
    public async Task EnsureAsync(
        MfaAccount account,
        bool overwriteExisting,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var secretBytes = Base32.Decode(account.TotpSecretBase32);

        await organization.EnsureActiveEmployeeAsync(
            new EnsureActiveEmployeeRequest(
                account.EmployeeId,
                account.EmployeeNumber,
                account.DisplayName,
                account.Email,
                account.RoleCode,
                account.RoleAssignmentId,
                account.Reason,
                account.RoleScopeDepartmentId,
                account.DepartmentMembershipId,
                account.DepartmentId,
                account.AdditionalRoleAssignments),
            cancellationToken);
        await organization.EnsureIdentityLinkAsync(
            new EnsureIdentityLinkRequest(
                account.EmployeeId,
                account.IdentityLinkId,
                HumanAccess.TemporaryProvider,
                account.EmployeeId.ToString()),
            cancellationToken);

        await EnsureCredentialAsync(account, now, overwriteExisting, cancellationToken);
        await EnsureMfaMethodAsync(account, now, secretBytes, overwriteExisting, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureCredentialAsync(
        MfaAccount account,
        DateTimeOffset now,
        bool overwriteExisting,
        CancellationToken cancellationToken)
    {
        var credential = await dbContext.Set<EmployeeCredential>()
            .SingleOrDefaultAsync(row => row.EmployeeId == account.EmployeeId && row.RevokedAt == null, cancellationToken);
        if (credential is null)
        {
            dbContext.Set<EmployeeCredential>().Add(
                IdentityEmployeeFactory.CreateCredential(
                    account.EmployeeId,
                    passwordHasher.Hash(account.Password),
                    now,
                    mfaEnabled: true));
            return;
        }

        if (!overwriteExisting)
        {
            if (!credential.MfaEnabled)
            {
                credential.MfaEnabled = true;
                credential.UpdatedAt = now;
            }

            return;
        }

        credential.PasswordHash = passwordHasher.Hash(account.Password);
        credential.MfaEnabled = true;
        credential.UpdatedAt = now;
    }

    private async Task EnsureMfaMethodAsync(
        MfaAccount account,
        DateTimeOffset now,
        byte[] secretBytes,
        bool overwriteExisting,
        CancellationToken cancellationToken)
    {
        var method = await dbContext.Set<MfaMethod>().SingleOrDefaultAsync(
            row => row.EmployeeId == account.EmployeeId
                && row.IsVerified
                && row.DisabledAt == null,
            cancellationToken);
        if (method is null)
        {
            dbContext.Set<MfaMethod>().Add(new MfaMethod
            {
                Id = account.MfaMethodId,
                EmployeeId = account.EmployeeId,
                MethodType = MfaMethodType.Totp,
                ProtectedSecret = protector.Protect(secretBytes),
                IsVerified = true,
                CreatedAt = now,
                VerifiedAt = now,
            });
            return;
        }

        if (HoldsSecret(method.ProtectedSecret, secretBytes))
        {
            return;
        }

        if (!overwriteExisting)
        {
            // Either the holder re-enrolled their own authenticator (fine) or the Data Protection key ring changed and
            // the stored secret is unreadable. Do not guess; the operator opts in to a resync explicitly.
            logger.LogWarning(
                "MFA method for {Email} differs from the configured secret and was left unchanged. Set the resync option to overwrite it.",
                account.Email);
            return;
        }

        logger.LogWarning("Re-protecting the configured TOTP secret for {Email} (resync requested).", account.Email);
        method.ProtectedSecret = protector.Protect(secretBytes);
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
}

internal static class Base32
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static bool TryDecode(string? input, out byte[] bytes)
    {
        bytes = [];
        if (string.IsNullOrWhiteSpace(input))
        {
            return false;
        }

        var cleaned = input.Trim().TrimEnd('=').ToUpperInvariant();
        var output = new List<byte>(cleaned.Length * 5 / 8);
        var buffer = 0;
        var bitsLeft = 0;
        foreach (var ch in cleaned)
        {
            var value = Alphabet.IndexOf(ch);
            if (value < 0)
            {
                return false;
            }

            buffer = (buffer << 5) | value;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                output.Add((byte)((buffer >> (bitsLeft - 8)) & 0xFF));
                bitsLeft -= 8;
            }
        }

        bytes = output.ToArray();
        return true;
    }

    public static byte[] Decode(string input) =>
        TryDecode(input, out var bytes) ? bytes : throw new InvalidOperationException("Invalid Base32 value.");
}
