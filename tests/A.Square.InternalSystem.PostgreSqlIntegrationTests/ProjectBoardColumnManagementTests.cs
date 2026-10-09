using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Projects.Application;
using A.Square.InternalSystem.Projects.Domain;
using A.Square.InternalSystem.TaskManagement.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>
/// Manager-customizable board columns (add/rename/reorder/delete), added on top of D-041's Projects module.
/// Covers authorization (Manager and CEO-non-member allowed, Member denied), the two delete business rules, optimistic
/// concurrency on rename, the cross-project columnId guard, and that a deleted column is truly invisible (soft
/// delete, AGENTS.md §5) rather than removed from the row.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class ProjectBoardColumnManagementTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Manager_can_add_rename_reorder_and_delete_an_empty_column_each_writing_audit()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database, "Manager Owner");
        var project = await SeedProjectAsync(database, owner.Id);
        database.ProjectMembers.Add(new ProjectMember(project.Id, owner.Id, ProjectMemberRoles.Manager));
        var board = new ProjectBoard(Guid.NewGuid(), project.Id);
        database.ProjectBoards.Add(board);
        var existing = new ProjectBoardColumn(Guid.NewGuid(), board.Id, "Backlog", 0, Guid.NewGuid());
        database.ProjectBoardColumns.Add(existing);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var commands = new DatabaseProjectsCommandService(database, new SharedAuditEventWriter(database), TimeProvider.System);
        var manager = Context(owner.Id);

        var added = await commands.AddColumnAsync(
            manager, project.Id, new ProjectAddColumnDocument("Review"), Guid.NewGuid(), TestContext.Current.CancellationToken);
        var addedColumn = Assert.IsType<ProjectColumnMutationResult.Success>(added).Column;
        Assert.Equal("Review", addedColumn.Name);
        Assert.Equal(1, addedColumn.Order);
        Assert.NotEqual(Guid.Empty, addedColumn.RowVersion);

        var renamed = await commands.RenameColumnAsync(
            manager,
            project.Id,
            addedColumn.Id,
            new ProjectRenameColumnDocument("Review & QA", addedColumn.RowVersion),
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        var renamedColumn = Assert.IsType<ProjectColumnMutationResult.Success>(renamed).Column;
        Assert.Equal("Review & QA", renamedColumn.Name);
        Assert.NotEqual(addedColumn.RowVersion, renamedColumn.RowVersion);

        var reordered = await commands.ReorderColumnsAsync(
            manager,
            project.Id,
            new ProjectReorderColumnsDocument([renamedColumn.Id, existing.Id]),
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        var reorderedColumns = Assert.IsType<ProjectReorderColumnsResult.Success>(reordered).Columns;
        Assert.Equal(renamedColumn.Id, reorderedColumns[0].Id);
        Assert.Equal(existing.Id, reorderedColumns[1].Id);

        var deleted = await commands.DeleteColumnAsync(
            manager, project.Id, renamedColumn.Id, Guid.NewGuid(), TestContext.Current.CancellationToken);
        Assert.IsType<ProjectMutationResult.Success>(deleted);

        var events = await database.SharedAuditEvents
            .Where(e => e.ModuleCode == ProjectsAuditCodes.ModuleCode)
            .Select(e => e.ActionCode)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Contains(ProjectsAuditCodes.ProjectBoardColumnAdded, events);
        Assert.Contains(ProjectsAuditCodes.ProjectBoardColumnRenamed, events);
        Assert.Contains(ProjectsAuditCodes.ProjectBoardColumnsReordered, events);
        Assert.Contains(ProjectsAuditCodes.ProjectBoardColumnDeleted, events);
    }

    [Fact]
    public async Task Ceo_who_is_not_a_member_can_add_a_column()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database, "Owner");
        var ceo = await SeedEmployeeAsync(database, "Ceo");
        var project = await SeedProjectAsync(database, owner.Id);
        var board = new ProjectBoard(Guid.NewGuid(), project.Id);
        database.ProjectBoards.Add(board);
        database.ProjectBoardColumns.Add(new ProjectBoardColumn(Guid.NewGuid(), board.Id, "Backlog", 0, Guid.NewGuid()));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var commands = new DatabaseProjectsCommandService(database, new SharedAuditEventWriter(database), TimeProvider.System);

        var result = await commands.AddColumnAsync(
            Context(ceo.Id, "CEO"),
            project.Id,
            new ProjectAddColumnDocument("Done"),
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);

        Assert.IsType<ProjectColumnMutationResult.Success>(result);
    }

    [Fact]
    public async Task Member_role_is_denied_for_every_column_mutation()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database, "Owner");
        var member = await SeedEmployeeAsync(database, "Plain Member");
        var project = await SeedProjectAsync(database, owner.Id);
        database.ProjectMembers.Add(new ProjectMember(project.Id, member.Id, ProjectMemberRoles.Member));
        var board = new ProjectBoard(Guid.NewGuid(), project.Id);
        database.ProjectBoards.Add(board);
        var column = new ProjectBoardColumn(Guid.NewGuid(), board.Id, "Backlog", 0, Guid.NewGuid());
        database.ProjectBoardColumns.Add(column);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var commands = new DatabaseProjectsCommandService(database, new SharedAuditEventWriter(database), TimeProvider.System);
        var plainMember = Context(member.Id);

        Assert.IsType<ProjectColumnMutationResult.Denied>(
            await commands.AddColumnAsync(plainMember, project.Id, new ProjectAddColumnDocument("X"), Guid.NewGuid(), TestContext.Current.CancellationToken));
        Assert.IsType<ProjectColumnMutationResult.Denied>(
            await commands.RenameColumnAsync(plainMember, project.Id, column.Id, new ProjectRenameColumnDocument("X", column.RowVersion), Guid.NewGuid(), TestContext.Current.CancellationToken));
        Assert.IsType<ProjectReorderColumnsResult.Denied>(
            await commands.ReorderColumnsAsync(plainMember, project.Id, new ProjectReorderColumnsDocument([column.Id]), Guid.NewGuid(), TestContext.Current.CancellationToken));
        Assert.IsType<ProjectMutationResult.Denied>(
            await commands.DeleteColumnAsync(plainMember, project.Id, column.Id, Guid.NewGuid(), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Delete_rejects_a_column_with_active_tasks_and_rejects_the_last_remaining_column()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database, "Manager Owner");
        var project = await SeedProjectAsync(database, owner.Id);
        database.ProjectMembers.Add(new ProjectMember(project.Id, owner.Id, ProjectMemberRoles.Manager));
        var board = new ProjectBoard(Guid.NewGuid(), project.Id);
        database.ProjectBoards.Add(board);
        var busyColumn = new ProjectBoardColumn(Guid.NewGuid(), board.Id, "Backlog", 0, Guid.NewGuid());
        var emptyColumn = new ProjectBoardColumn(Guid.NewGuid(), board.Id, "Todo", 1, Guid.NewGuid());
        database.ProjectBoardColumns.AddRange(busyColumn, emptyColumn);
        var occupyingTask = new TaskItem(
            Guid.NewGuid(),
            "Occupies the column",
            null,
            TaskPriorities.Normal,
            DateTimeOffset.UtcNow.AddDays(1),
            "Etc/UTC",
            owner.Id,
            DateTimeOffset.UtcNow,
            Guid.NewGuid())
        {
            ProjectId = project.Id,
            ColumnId = busyColumn.Id,
            Position = 0,
        };
        database.TaskItems.Add(occupyingTask);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var commands = new DatabaseProjectsCommandService(database, new SharedAuditEventWriter(database), TimeProvider.System);
        var manager = Context(owner.Id);

        var busyResult = await commands.DeleteColumnAsync(
            manager, project.Id, busyColumn.Id, Guid.NewGuid(), TestContext.Current.CancellationToken);
        Assert.IsType<ProjectMutationResult.DomainConflict>(busyResult);

        var emptyResult = await commands.DeleteColumnAsync(
            manager, project.Id, emptyColumn.Id, Guid.NewGuid(), TestContext.Current.CancellationToken);
        Assert.IsType<ProjectMutationResult.Success>(emptyResult);

        // Now only busyColumn remains - deleting it is rejected as the last column, independent of its tasks.
        // Cancel (not hard-delete - AGENTS.md §5) the occupying task so this second assertion isolates the
        // "last column" rule from the "has active tasks" rule already covered above.
        occupyingTask.Cancel(owner.Id, DateTimeOffset.UtcNow);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        var lastResult = await commands.DeleteColumnAsync(
            manager, project.Id, busyColumn.Id, Guid.NewGuid(), TestContext.Current.CancellationToken);
        Assert.IsType<ProjectMutationResult.DomainConflict>(lastResult);
    }

    [Fact]
    public async Task Rename_with_a_stale_row_version_conflicts_and_the_fresh_version_then_works()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database, "Manager Owner");
        var project = await SeedProjectAsync(database, owner.Id);
        database.ProjectMembers.Add(new ProjectMember(project.Id, owner.Id, ProjectMemberRoles.Manager));
        var board = new ProjectBoard(Guid.NewGuid(), project.Id);
        database.ProjectBoards.Add(board);
        var column = new ProjectBoardColumn(Guid.NewGuid(), board.Id, "Backlog", 0, Guid.NewGuid());
        database.ProjectBoardColumns.Add(column);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        var staleRowVersion = column.RowVersion;

        var commands = new DatabaseProjectsCommandService(database, new SharedAuditEventWriter(database), TimeProvider.System);
        var manager = Context(owner.Id);

        var firstRename = await commands.RenameColumnAsync(
            manager, project.Id, column.Id, new ProjectRenameColumnDocument("First", staleRowVersion), Guid.NewGuid(), TestContext.Current.CancellationToken);
        var firstColumn = Assert.IsType<ProjectColumnMutationResult.Success>(firstRename).Column;

        var staleRetry = await commands.RenameColumnAsync(
            manager, project.Id, column.Id, new ProjectRenameColumnDocument("Second", staleRowVersion), Guid.NewGuid(), TestContext.Current.CancellationToken);
        Assert.IsType<ProjectColumnMutationResult.ConcurrencyConflict>(staleRetry);

        var freshRetry = await commands.RenameColumnAsync(
            manager, project.Id, column.Id, new ProjectRenameColumnDocument("Second", firstColumn.RowVersion), Guid.NewGuid(), TestContext.Current.CancellationToken);
        Assert.IsType<ProjectColumnMutationResult.Success>(freshRetry);
    }

    [Fact]
    public async Task Rename_a_column_belonging_to_a_different_project_returns_not_found()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database, "Manager Owner");
        var projectA = await SeedProjectAsync(database, owner.Id);
        var projectB = await SeedProjectAsync(database, owner.Id);
        database.ProjectMembers.Add(new ProjectMember(projectA.Id, owner.Id, ProjectMemberRoles.Manager));
        database.ProjectMembers.Add(new ProjectMember(projectB.Id, owner.Id, ProjectMemberRoles.Manager));
        var boardB = new ProjectBoard(Guid.NewGuid(), projectB.Id);
        database.ProjectBoards.Add(boardB);
        var columnOnB = new ProjectBoardColumn(Guid.NewGuid(), boardB.Id, "Backlog", 0, Guid.NewGuid());
        database.ProjectBoardColumns.Add(columnOnB);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var commands = new DatabaseProjectsCommandService(database, new SharedAuditEventWriter(database), TimeProvider.System);

        // columnOnB is real and the caller manages projectA - but the column belongs to projectB's board, so this
        // must 404 exactly like a nonexistent column, never leaking that it exists elsewhere.
        var result = await commands.RenameColumnAsync(
            Context(owner.Id),
            projectA.Id,
            columnOnB.Id,
            new ProjectRenameColumnDocument("Hijacked", columnOnB.RowVersion),
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);

        Assert.IsType<ProjectColumnMutationResult.NotFound>(result);
    }

    [Fact]
    public async Task A_deleted_column_is_invisible_to_the_board_query_but_not_hard_deleted()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database, "Manager Owner");
        var project = await SeedProjectAsync(database, owner.Id);
        database.ProjectMembers.Add(new ProjectMember(project.Id, owner.Id, ProjectMemberRoles.Manager));
        var board = new ProjectBoard(Guid.NewGuid(), project.Id);
        database.ProjectBoards.Add(board);
        var toDelete = new ProjectBoardColumn(Guid.NewGuid(), board.Id, "Backlog", 0, Guid.NewGuid());
        var toKeep = new ProjectBoardColumn(Guid.NewGuid(), board.Id, "Todo", 1, Guid.NewGuid());
        database.ProjectBoardColumns.AddRange(toDelete, toKeep);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var commands = new DatabaseProjectsCommandService(database, new SharedAuditEventWriter(database), TimeProvider.System);
        var deleteResult = await commands.DeleteColumnAsync(
            Context(owner.Id), project.Id, toDelete.Id, Guid.NewGuid(), TestContext.Current.CancellationToken);
        Assert.IsType<ProjectMutationResult.Success>(deleteResult);

        var queries = new DatabaseProjectsQueryService(database, new NoLinkedConversation());
        var boardResult = await queries.GetBoardAsync(Context(owner.Id), project.Id, TestContext.Current.CancellationToken);
        var boardDto = Assert.IsType<ProjectQueryResult<ProjectBoardDto>.Success>(boardResult).Value;
        Assert.DoesNotContain(boardDto.Columns, c => c.Id == toDelete.Id);
        Assert.Contains(boardDto.Columns, c => c.Id == toKeep.Id);

        // Still present underneath the query filter - AGENTS.md §5, no hard deletes.
        var stillThere = await database.ProjectBoardColumns
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(c => c.Id == toDelete.Id, TestContext.Current.CancellationToken);
        Assert.NotNull(stillThere);
        Assert.NotNull(stillThere!.RemovedAt);
    }

    private static CurrentEmployeeAuthorizationContext Context(Guid employeeId, string? globalRoleCode = null) =>
        new(
            employeeId,
            "Active",
            null,
            globalRoleCode is null
                ? ImmutableArray<ActiveRoleGrant>.Empty
                : [new ActiveRoleGrant(globalRoleCode, null)],
            ImmutableArray<ActiveOrganizationalGroup>.Empty);

    private static async Task<Project> SeedProjectAsync(InternalSystemDbContext database, Guid ownerId)
    {
        var project = new Project(
            Guid.NewGuid(),
            "Board column management test project",
            null,
            ownerId,
            departmentId: null,
            ownerId,
            null,
            null,
            DateTimeOffset.UtcNow,
            Guid.NewGuid());
        database.Projects.Add(project);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return project;
    }

    private static async Task<Employee> SeedEmployeeAsync(InternalSystemDbContext database, string name)
    {
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N")[..8],
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = name,
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = now,
            ActivatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        };
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return employee;
    }

    private sealed class NoLinkedConversation : A.Square.InternalSystem.Chat.Application.IChatProjectConversationDirectory
    {
        public Task<Guid?> GetGroupConversationIdAsync(Guid projectId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Guid?>(null);
    }
}
