using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Employment.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseCompanyIdentityLinkBootstrapService(
    InternalSystemDbContext database,
    IEmployeeIdentityLinkRequestService identityLinkRequests,
    IHostEnvironment hostEnvironment)
    : ICompanyIdentityLinkBootstrapService
{
    public async Task<CompanyBootstrapResult> ExecuteAsync(
        CompanyManifest manifest,
        CompanyBootstrapMode mode,
        CancellationToken cancellationToken = default)
    {
        var structural = CompanyManifestParser.ValidateStructure(manifest);
        if (structural.Count > 0)
        {
            return CompanyBootstrapResult.Validation(structural);
        }

        if (mode == CompanyBootstrapMode.ValidateOnly)
        {
            return CompanyBootstrapResult.Success("identity-link validate-only completed with zero writes.", 0, 0);
        }

        if (mode == CompanyBootstrapMode.DryRun)
        {
            return CompanyBootstrapResult.Refused(
                "identity-link does not support dry-run because RequestLinkAsync commits independently.");
        }

        if (BootstrapEnvironmentGuard.RefuseUnlessDevelopment(hostEnvironment, "Identity-link bootstrap") is { } refused)
        {
            return refused;
        }

        var created = 0;
        var matched = 0;
        var failed = 0;
        var issues = new List<CompanyBootstrapIssue>();
        var ceoId = manifest.Employees.Single(employee => employee.IsBootstrapCeo).EmployeeId;

        for (var index = 0; index < manifest.IdentityLinks.Count; index++)
        {
            var path = $"identityLinks[{index}]";
            var link = manifest.IdentityLinks[index];
            var employeeExists = await database.Employees.AsNoTracking()
                .AnyAsync(employee => employee.Id == link.EmployeeId, cancellationToken);
            if (!employeeExists)
            {
                failed++;
                issues.Add(new(path, "Employee does not exist; apply company-workforce first."));
                continue;
            }

            var existing = await database.EmployeeIdentityLinks.AsNoTracking()
                .Where(candidate =>
                    candidate.UnlinkedAt == null &&
                    candidate.EmployeeId == link.EmployeeId &&
                    candidate.IdentityProvider == link.Provider &&
                    candidate.TenantId == link.TenantId)
                .ToListAsync(cancellationToken);

            var exact = existing.SingleOrDefault(candidate =>
                string.Equals(candidate.SubjectId, link.SubjectId, StringComparison.Ordinal));
            if (exact is not null)
            {
                matched++;
                continue;
            }

            if (existing.Count > 0)
            {
                failed++;
                issues.Add(new(path, "Active identity link exists with a different subject for this employee/provider/tenant."));
                continue;
            }

            try
            {
                await identityLinkRequests.RequestLinkAsync(
                    new LinkEmployeeIdentityRequest(
                        link.EmployeeId,
                        link.Provider,
                        link.TenantId,
                        link.SubjectId,
                        DateTimeOffset.UtcNow,
                        ceoId),
                    cancellationToken);
                created++;
            }
            catch (Exception ex)
            {
                failed++;
                issues.Add(new(path, $"Identity link failed: {ex.Message}"));
            }
        }

        if (failed > 0)
        {
            return CompanyBootstrapResult.Partial(
                "Identity-link phase completed with failures. Rerun the idempotent identity-link command. No secrets are included.",
                created,
                matched,
                failed,
                issues);
        }

        return CompanyBootstrapResult.Success("identity-link apply completed.", created, matched);
    }
}
