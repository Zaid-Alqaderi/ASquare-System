using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Authorization;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Employees;
using A.Square.InternalSystem.Identity.Domain.Mfa;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrgEmployee = A.Square.InternalSystem.Organization.Domain.Employee;
using OrgEmploymentStatus = A.Square.InternalSystem.Organization.Domain.EmploymentStatus;
using OrgRoleAssignment = A.Square.InternalSystem.Organization.Domain.EmployeeRoleAssignment;
using OrgFoundation = A.Square.InternalSystem.Organization.Domain.FoundationReferenceData;
using OrgIdentityLink = A.Square.InternalSystem.Organization.Domain.EmployeeIdentityLink;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development-only admin with a fixed password and TOTP secret so local login works end-to-end.
/// </summary>
public sealed class IdentityDevelopmentAdminSeeder(
    IInternalSystemDbSession dbContext,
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

    private static readonly Guid IdentityAdminRoleId = Guid.Parse("42000000-0000-0000-0000-0000000000A1");
    private static readonly Guid IdentityAdminAssignmentId = Guid.Parse("44000000-0000-0000-0000-0000000000A1");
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

        await EnsureIdentityEmployeeAsync(now, secretBytes, cancellationToken);
        await EnsureOrgEmployeeAndAdminRoleAsync(now, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogWarning(
            "Development admin ready: email={Email} password={Password} totpSecret={TotpSecret}",
            AdminEmail,
            AdminPassword,
            TotpSecretBase32);
    }

    private async Task EnsureIdentityEmployeeAsync(
        DateTimeOffset now,
        byte[] secretBytes,
        CancellationToken cancellationToken)
    {
        var normalizedEmail = IdentityEmail.Normalize(AdminEmail);
        var employee = await dbContext.Set<Employee>()
            .SingleOrDefaultAsync(row => row.NormalizedEmail == normalizedEmail, cancellationToken);

        if (employee is null)
        {
            employee = IdentityEmployeeFactory.CreateActive(
                AdminEmail,
                "Admin",
                "User",
                now,
                AdminEmployeeId);
            employee.MfaEnabled = true;
            dbContext.Set<Employee>().Add(employee);
            dbContext.Set<EmployeeCredential>().Add(
                IdentityEmployeeFactory.CreateCredential(
                    employee.Id,
                    passwordHasher.Hash(AdminPassword),
                    now));
        }
        else
        {
            employee.MfaEnabled = true;
            employee.Status = EmployeeStatus.Active;
            employee.UpdatedAt = now;

            var credential = await dbContext.Set<EmployeeCredential>()
                .SingleOrDefaultAsync(row => row.EmployeeId == employee.Id, cancellationToken);
            if (credential is null)
            {
                dbContext.Set<EmployeeCredential>().Add(
                    IdentityEmployeeFactory.CreateCredential(
                        employee.Id,
                        passwordHasher.Hash(AdminPassword),
                        now));
            }
            else
            {
                credential.PasswordHash = passwordHasher.Hash(AdminPassword);
                credential.UpdatedAt = now;
            }
        }

        var hasMethod = await dbContext.Set<MfaMethod>().AnyAsync(
            method => method.EmployeeId == employee.Id
                && method.IsVerified
                && method.DisabledAt == null,
            cancellationToken);
        if (!hasMethod)
        {
            dbContext.Set<MfaMethod>().Add(new MfaMethod
            {
                Id = MfaMethodId,
                EmployeeId = employee.Id,
                MethodType = MfaMethodType.Totp,
                ProtectedSecret = protector.Protect(secretBytes),
                IsVerified = true,
                CreatedAt = now,
                VerifiedAt = now,
            });
        }

        if (!await dbContext.Set<Role>().AnyAsync(role => role.Id == IdentityAdminRoleId, cancellationToken))
        {
            dbContext.Set<Role>().Add(new Role
            {
                Id = IdentityAdminRoleId,
                Name = "Administration",
                NormalizedName = "ADMINISTRATION",
                Description = "Development global administration",
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        if (!await dbContext.Set<EmployeeRole>().AnyAsync(
                assignment => assignment.Id == IdentityAdminAssignmentId, cancellationToken))
        {
            dbContext.Set<EmployeeRole>().Add(new EmployeeRole
            {
                Id = IdentityAdminAssignmentId,
                EmployeeId = employee.Id,
                RoleId = IdentityAdminRoleId,
                AssignedAt = now,
            });
        }
    }

    private async Task EnsureOrgEmployeeAndAdminRoleAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!await dbContext.Set<OrgEmployee>().AnyAsync(employee => employee.Id == AdminEmployeeId, cancellationToken))
        {
            dbContext.Set<OrgEmployee>().Add(new OrgEmployee
            {
                Id = AdminEmployeeId,
                EmployeeNumber = "DEV-ADMIN-001",
                DisplayName = "Admin User",
                WorkEmail = AdminEmail,
                EmploymentStatus = OrgEmploymentStatus.Active,
                HiredAt = now,
                ActivatedAt = now,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        if (!await dbContext.Set<OrgIdentityLink>().AnyAsync(
                link => link.Id == IdentityLinkId
                    || (link.UnlinkedAt == null
                        && link.IdentityProvider == HumanAccess.TemporaryProvider
                        && link.TenantId == null
                        && link.SubjectId == AdminEmployeeId.ToString()),
                cancellationToken))
        {
            dbContext.Set<OrgIdentityLink>().Add(new OrgIdentityLink
            {
                Id = IdentityLinkId,
                EmployeeId = AdminEmployeeId,
                IdentityProvider = HumanAccess.TemporaryProvider,
                TenantId = null,
                SubjectId = AdminEmployeeId.ToString(),
                LinkedAt = now,
            });
        }

        if (!await dbContext.Set<OrgRoleAssignment>().AnyAsync(
                assignment => assignment.Id == OrgRoleAssignmentId
                    || (assignment.EmployeeId == AdminEmployeeId
                        && assignment.RoleId == OrgFoundation.Roles.AdministrationId
                        && assignment.EndedAt == null),
                cancellationToken))
        {
            dbContext.Set<OrgRoleAssignment>().Add(new OrgRoleAssignment
            {
                Id = OrgRoleAssignmentId,
                EmployeeId = AdminEmployeeId,
                RoleId = OrgFoundation.Roles.AdministrationId,
                ScopeDepartmentId = null,
                StartedAt = now,
                AssignedByEmployeeId = AdminEmployeeId,
                Reason = "Development admin seed",
                CreatedAt = now,
            });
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
