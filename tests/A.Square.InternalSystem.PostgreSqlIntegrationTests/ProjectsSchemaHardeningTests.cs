using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Projects.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class ProjectsSchemaHardeningTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Removed_members_are_soft_deleted_and_hidden_from_every_default_read()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database);
        var member = await SeedEmployeeAsync(database);
        var project = await SeedProjectAsync(database, owner.Id);
        database.ProjectMembers.Add(new ProjectMember(project.Id, member.Id, ProjectMemberRoles.Member));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Single(await database.ProjectMembers.ToListAsync(TestContext.Current.CancellationToken));

        var tracked = await database.ProjectMembers.SingleAsync(TestContext.Current.CancellationToken);
        tracked.Remove(DateTimeOffset.UtcNow);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Empty(await database.ProjectMembers.ToListAsync(TestContext.Current.CancellationToken));
        Assert.False(await database.ProjectMembers.AnyAsync(m => m.EmployeeId == member.Id, TestContext.Current.CancellationToken));
        var removed = await database.ProjectMembers.IgnoreQueryFilters().SingleAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(removed.RemovedAt);

        // The row is reused when the member comes back (primary key is project + employee).
        removed.Reinstate(ProjectMemberRoles.Viewer);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        var back = Assert.Single(await database.ProjectMembers.ToListAsync(TestContext.Current.CancellationToken));
        Assert.Equal(ProjectMemberRoles.Viewer, back.Role);
        Assert.Null(back.RemovedAt);
    }

    [Fact]
    public async Task Active_member_partial_index_exists_and_covers_only_active_rows()
    {
        await using var database = _testDatabase.CreateDbContext();
        var definition = await database.Database
            .SqlQueryRaw<string>(
                "SELECT indexdef AS \"Value\" FROM pg_indexes WHERE schemaname = 'internal' AND indexname = 'ix_project_members_active'")
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Contains("(project_id, employee_id)", definition, StringComparison.Ordinal);
        Assert.Contains("WHERE (removed_at IS NULL)", definition, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Chat_project_link_is_allowed_only_on_group_conversations_and_is_unique()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database);
        var other = await SeedEmployeeAsync(database);
        var project = await SeedProjectAsync(database, owner.Id);
        var (first, second) = owner.Id.CompareTo(other.Id) < 0 ? (owner.Id, other.Id) : (other.Id, owner.Id);

        var direct = await Assert.ThrowsAsync<PostgresException>(() => InsertConversationAsync(
            database, "Direct", title: null, first, second, owner.Id, project.Id));
        Assert.Equal("ck_chat_conversations_project_group_only", direct.ConstraintName);

        await InsertConversationAsync(database, "Group", "Project chat", null, null, owner.Id, project.Id);
        await InsertConversationAsync(database, "Group", "Plain group", null, null, owner.Id, projectId: null);
        await InsertConversationAsync(database, "Direct", title: null, first, second, owner.Id, projectId: null);

        var duplicate = await Assert.ThrowsAsync<PostgresException>(() => InsertConversationAsync(
            database, "Group", "Second chat for the same project", null, null, owner.Id, project.Id));
        Assert.Equal("ux_chat_conversations_project_id", duplicate.ConstraintName);
    }

    private static async Task InsertConversationAsync(
        InternalSystemDbContext database,
        string type,
        string? title,
        Guid? directFirst,
        Guid? directSecond,
        Guid createdBy,
        Guid? projectId)
    {
        try
        {
            await database.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO internal.chat_conversations
                    (id, conversation_type, title, created_by_employee_id, direct_first_employee_id,
                     direct_second_employee_id, project_id, created_at, row_version)
                VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, now(), {7})
                """,
                [Guid.NewGuid(), type, title!, createdBy, directFirst!, directSecond!, projectId!, Guid.NewGuid()],
                TestContext.Current.CancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is not null)
        {
            throw exception.InnerException;
        }
    }

    private static async Task<Project> SeedProjectAsync(InternalSystemDbContext database, Guid ownerId)
    {
        var project = new Project(
            Guid.NewGuid(), "Schema project", null, ownerId, null, ownerId, null, null, DateTimeOffset.UtcNow, Guid.NewGuid());
        database.Projects.Add(project);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return project;
    }

    private static async Task<Employee> SeedEmployeeAsync(InternalSystemDbContext database)
    {
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N"),
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = "Projects schema employee",
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = DateTimeOffset.UtcNow,
            ActivatedAt = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return employee;
    }
}
