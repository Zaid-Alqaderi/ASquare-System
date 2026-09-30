using System.Net.Mail;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Infrastructure.Security;
using A.Square.InternalSystem.Organization.Application.Provisioning;
using Microsoft.Extensions.Configuration;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

public sealed class IdentityDevelopmentRoleAccountsSeeder(
    IConfiguration configuration,
    MfaAccountProvisioner provisioner)
{
    private const string Section = "Identity:DevelopmentRoleAccounts";

    private static readonly Guid EmployeeId = Guid.Parse("40000000-0000-0000-0000-0000000000E1");
    private static readonly Guid HeadId = Guid.Parse("40000000-0000-0000-0000-0000000000E2");
    private static readonly Guid AdministrationId = Guid.Parse("40000000-0000-0000-0000-0000000000E3");
    private static readonly Guid CeoId = Guid.Parse("40000000-0000-0000-0000-0000000000E4");

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var settings = configuration.GetSection(Section);
        if (!settings.GetValue<bool>("Enabled"))
        {
            return;
        }

        var employee = ReadAccount(settings, "Employee");
        var head = ReadAccount(settings, "HeadOfDepartment");
        var administration = ReadAccount(settings, "Administration");
        var ceo = ReadAccount(settings, "CEO");
        var resync = settings.GetValue<bool>("Resync");

        await provisioner.EnsureAsync(CreateAccount(
            EmployeeId, "DEV-ROLE-EMPLOYEE", "Development Employee", employee,
            RoleCodes.Employee, "46000000-0000-0000-0000-0000000000E1",
            "45000000-0000-0000-0000-0000000000E1", "47000000-0000-0000-0000-0000000000E1"),
            overwriteExisting: resync, cancellationToken);

        await provisioner.EnsureAsync(CreateAccount(
            HeadId, "DEV-ROLE-MARKETING-HEAD", "Development Marketing Head", head,
            RoleCodes.Employee, "46000000-0000-0000-0000-0000000000E2",
            "45000000-0000-0000-0000-0000000000E2", "47000000-0000-0000-0000-0000000000E2") with
        {
            DepartmentMembershipId = Guid.Parse("48000000-0000-0000-0000-0000000000E2"),
            DepartmentId = WellKnownDepartmentIds.Marketing,
            AdditionalRoleAssignments =
            [
                new(RoleCodes.HeadOfDepartment,
                    Guid.Parse("46000000-0000-0000-0000-0000000001E2"),
                    WellKnownDepartmentIds.Marketing),
            ],
        }, overwriteExisting: resync, cancellationToken);

        await provisioner.EnsureAsync(CreateAccount(
            AdministrationId, "DEV-ROLE-ADMIN", "Development Administrator", administration,
            RoleCodes.Employee, "46000000-0000-0000-0000-0000000000E3",
            "45000000-0000-0000-0000-0000000000E3", "47000000-0000-0000-0000-0000000000E3") with
        {
            AdditionalRoleAssignments =
            [new(RoleCodes.Administration, Guid.Parse("46000000-0000-0000-0000-0000000001E3"))],
        }, overwriteExisting: resync, cancellationToken);

        await provisioner.EnsureAsync(CreateAccount(
            CeoId, "DEV-ROLE-CEO", "Development Chief Executive", ceo,
            RoleCodes.CEO, "46000000-0000-0000-0000-0000000000E4",
            "45000000-0000-0000-0000-0000000000E4", "47000000-0000-0000-0000-0000000000E4"),
            overwriteExisting: resync, cancellationToken);
    }

    private static DevelopmentAccount ReadAccount(IConfigurationSection settings, string role)
    {
        var section = settings.GetSection(role);
        var email = section["Email"]?.Trim();
        var password = section["Password"];
        var totpSecret = section["TotpSecret"]?.Trim();

        if (!IsSyntheticEmail(email))
        {
            throw new InvalidOperationException($"{Section}:{role}:Email must use the a-square.org domain.");
        }

        if (!IdentityPasswordRules.IsValid(password))
        {
            throw new InvalidOperationException($"{Section}:{role}:Password does not meet Identity password rules.");
        }

        if (totpSecret is null
            || totpSecret.TrimEnd('=').Length < CeoBootstrap.MinimumTotpSecretLength
            || !Base32.TryDecode(totpSecret, out _))
        {
            throw new InvalidOperationException($"{Section}:{role}:TotpSecret must be valid Base32 with at least 16 characters.");
        }

        return new DevelopmentAccount(email!, password!, totpSecret);
    }

    private static MfaAccount CreateAccount(
        Guid employeeId,
        string employeeNumber,
        string displayName,
        DevelopmentAccount account,
        string roleCode,
        string roleAssignmentId,
        string identityLinkId,
        string mfaMethodId) => new(
        employeeId,
        employeeNumber,
        displayName,
        account.Email,
        roleCode,
        account.Password,
        account.TotpSecret,
        Guid.Parse(roleAssignmentId),
        Guid.Parse(identityLinkId),
        Guid.Parse(mfaMethodId),
        "Synthetic Development role fixture");

    private static bool IsSyntheticEmail(string? email) =>
        !string.IsNullOrWhiteSpace(email)
        && MailAddress.TryCreate(email, out var address)
        && string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase)
        && string.Equals(address.Host, "a-square.org", StringComparison.OrdinalIgnoreCase);

    private sealed record DevelopmentAccount(string Email, string Password, string TotpSecret);
}