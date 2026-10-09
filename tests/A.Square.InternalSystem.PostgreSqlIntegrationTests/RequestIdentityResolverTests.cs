using System.Data.Common;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>
/// D-035: the request identity's subject is <c>employees.id</c>. The resolver reads it directly; an employee needs no
/// <c>employee_identity_links</c> row, and the resolver never queries that table.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class RequestIdentityResolverTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task An_employee_with_no_identity_link_resolves_from_sub_alone_and_the_links_table_is_never_queried()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedEmployeeAsync(EmploymentStatus.Active, cancellationToken);
        var capture = new SqlCapture();
        await using var database = _testDatabase.CreateDbContext(capture);

        var context = await new DatabaseCurrentEmployeeContextResolver(database)
            .ResolveAsync(new ExternalRequestIdentity(true, null, null, employeeId.ToString("D")), cancellationToken);

        Assert.NotNull(context);
        Assert.Equal(employeeId, context.EmployeeId);
        Assert.Equal(nameof(EmploymentStatus.Active), context.EmploymentStatus);
        Assert.Contains(context.Roles, role => role.RoleCode == "Administration");
        Assert.Equal(FoundationReferenceData.Departments.ItSolutionsId, context.ActiveDepartmentId);

        // The resolver did query the database (the employee, directly), and never the links table.
        Assert.Contains(capture.Commands, sql => sql.Contains("internal.employees", StringComparison.Ordinal));
        Assert.DoesNotContain(capture.Commands, sql => sql.Contains("employee_identity_links", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Only_the_canonical_id_of_an_active_employee_resolves_and_provider_tenant_and_links_change_nothing()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var activeId = await SeedEmployeeAsync(EmploymentStatus.Active, cancellationToken);
        var deactivatedId = await SeedEmployeeAsync(EmploymentStatus.Deactivated, cancellationToken);
        var pendingId = await SeedEmployeeAsync(EmploymentStatus.PendingOnboarding, cancellationToken);
        await using var database = _testDatabase.CreateDbContext();
        database.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
        {
            Id = Guid.NewGuid(),
            EmployeeId = activeId,
            IdentityProvider = "cloudflare",
            TenantId = "tenant",
            SubjectId = "legacy-link-subject",
            LinkedAt = DateTimeOffset.UtcNow,
        });
        await database.SaveChangesAsync(cancellationToken);
        var resolver = new DatabaseCurrentEmployeeContextResolver(database);

        Task<CurrentEmployeeAuthorizationContext?> Resolve(bool authenticated, string? provider, string? tenant, string? subject) =>
            resolver.ResolveAsync(new ExternalRequestIdentity(authenticated, provider, tenant, subject), cancellationToken);

        // Provider and tenant are vestigial: with or without them, the employee resolves.
        Assert.Equal(activeId, (await Resolve(true, "cloudflare", "tenant", activeId.ToString("D")))!.EmployeeId);
        Assert.Equal(activeId, (await Resolve(true, null, null, activeId.ToString("D")))!.EmployeeId);

        // Everything else resolves to nobody.
        Assert.Null(await Resolve(true, "cloudflare", "tenant", "legacy-link-subject"));
        Assert.Null(await Resolve(true, null, null, deactivatedId.ToString("D")));
        Assert.Null(await Resolve(true, null, null, pendingId.ToString("D")));
        Assert.Null(await Resolve(true, null, null, Guid.NewGuid().ToString("D")));
        Assert.Null(await Resolve(true, null, null, activeId.ToString("N")));
        Assert.Null(await Resolve(true, null, null, Guid.Empty.ToString("D")));
        Assert.Null(await Resolve(true, null, null, null));
        Assert.Null(await Resolve(false, null, null, activeId.ToString("D")));
    }

    private async Task<Guid> SeedEmployeeAsync(EmploymentStatus status, CancellationToken cancellationToken)
    {
        await using var database = _testDatabase.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N"),
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = "Request Identity Employee",
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = status,
            HiredAt = now,
            ActivatedAt = status == EmploymentStatus.Active ? now : null,
            DeactivatedAt = status == EmploymentStatus.Deactivated ? now : null,
            CreatedAt = now,
            UpdatedAt = now,
        };
        database.Employees.Add(employee);
        database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            RoleId = FoundationReferenceData.Roles.AdministrationId,
            StartedAt = now,
            AssignedByEmployeeId = employee.Id,
            CreatedAt = now,
        });
        database.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            DepartmentId = FoundationReferenceData.Departments.ItSolutionsId,
            StartedAt = now,
            AssignedByEmployeeId = employee.Id,
            CreatedAt = now,
        });
        await database.SaveChangesAsync(cancellationToken);
        return employee.Id;
    }

    private sealed class SqlCapture : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result)
        {
            Commands.Add(command.CommandText);
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Commands.Add(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
