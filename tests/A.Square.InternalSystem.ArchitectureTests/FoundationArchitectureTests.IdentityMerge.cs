using System.Text.RegularExpressions;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.ArchitectureTests;

/// <summary>D-028: one employee model and one role model. Identity owns credentials, not employment.</summary>
public sealed partial class FoundationArchitectureTests
{
    private static readonly string[] DroppedIdentityTables =
    [
        "identity_employees",
        "identity_roles",
        "identity_employee_roles",
        "identity_permissions",
        "identity_role_permissions",
    ];

    [Fact]
    public void Identity_has_no_employee_role_or_permission_tables_and_every_employee_reference_targets_employees()
    {
        var model = new ModelBuilder();
        InternalModelConfigurationCatalog.Apply(model, InternalModelConfigurationCatalog.CreateApprovedContributors());

        var tables = model.Model.GetEntityTypes().Select(entity => entity.GetTableName()).ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain(tables, table => DroppedIdentityTables.Contains(table, StringComparer.Ordinal));

        var employeesTable = model.Model.FindEntityType(typeof(Employee))!;
        var identityEntities = model.Model.GetEntityTypes()
            .Where(entity => entity.GetTableName() is { } table && table.StartsWith("identity_", StringComparison.Ordinal))
            .ToArray();
        var withEmployeeId = identityEntities
            .Where(entity => entity.FindProperty("EmployeeId") is not null)
            .ToArray();
        Assert.NotEmpty(withEmployeeId);
        foreach (var entity in withEmployeeId)
        {
            var employeeKey = entity.GetForeignKeys().SingleOrDefault(key =>
                key.Properties.Any(property => property.Name == "EmployeeId"));
            Assert.True(
                employeeKey is not null && employeeKey.PrincipalEntityType == employeesTable,
                $"{entity.GetTableName()}.employee_id must have a real foreign key to employees.id.");
            Assert.Equal(DeleteBehavior.Restrict, employeeKey!.DeleteBehavior);
        }

        // Credential-level security state lives on the credential (D-028).
        var credential = model.Model.FindEntityType(typeof(EmployeeCredential))!;
        foreach (var column in new[]
                 {
                     "authentication_version", "mfa_enabled", "failed_login_count",
                     "lockout_level", "lockout_until", "last_login_at",
                 })
        {
            Assert.Contains(credential.GetProperties(), property => property.GetColumnName() == column);
        }
    }

    [Fact]
    public void Identity_and_host_never_write_organization_tables_directly()
    {
        var organizationWrites = new Regex(
            @"Set<\s*(?:Org\w*)?(?:Employee|EmployeeRoleAssignment|EmployeeIdentityLink|Role)\s*>\(\)\s*\.\s*Add"
            + @"|\.(?:Employees|EmployeeRoleAssignments|EmployeeIdentityLinks)\s*\.\s*(?:Add|Update|Remove)"
            + @"|new\s+(?:Org\w+|EmployeeRoleAssignment|EmployeeIdentityLink)\s*\{",
            RegexOptions.CultureInvariant);

        var offenders = ProductionSources()
            .Where(source => source.Key.Contains($"{Path.DirectorySeparatorChar}Identity{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || source.Key.Contains($"{Path.DirectorySeparatorChar}A.Square.InternalSystem.Host{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(source => organizationWrites.IsMatch(source.Value))
            .Select(source => Path.GetRelativePath(FindRepositoryRoot(), source.Key))
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.True(offenders.Length == 0, "Identity and Host must go through Organization application services: " + string.Join(", ", offenders));
    }

    /// <summary>
    /// D-034: Employment Portal writes none of Organization's tables. Its projects have no persistence or EF reference and
    /// no reference to Organization's domain, persistence or infrastructure; Organization's infrastructure owns the writer.
    /// </summary>
    [Fact]
    public void Employment_portal_has_no_persistence_access_and_organization_owns_its_writer()
    {
        var graph = LoadProductionGraph();
        var portalProjects = graph.Values
            .Where(project => project.Name.StartsWith("A.Square.InternalSystem.EmploymentPortal.", StringComparison.Ordinal))
            .ToArray();
        Assert.NotEmpty(portalProjects);
        Assert.All(
            portalProjects,
            project =>
            {
                Assert.DoesNotContain(project.Packages, package => package.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
                Assert.DoesNotContain(
                    project.References,
                    reference => graph[reference].Name is "A.Square.InternalSystem.Persistence.Abstractions"
                        or "A.Square.InternalSystem.Persistence"
                        or "A.Square.InternalSystem.Organization.Domain"
                        or "A.Square.InternalSystem.Organization.Persistence"
                        or "A.Square.InternalSystem.Organization.Infrastructure");
            });

        var organizationInfrastructure = typeof(A.Square.InternalSystem.Organization.Infrastructure.EmploymentPortal.OrganizationEmploymentCommandService);
        Assert.Contains(
            typeof(A.Square.InternalSystem.EmploymentPortal.Application.IEmploymentPortalCommandService),
            organizationInfrastructure.GetInterfaces());
    }
}
