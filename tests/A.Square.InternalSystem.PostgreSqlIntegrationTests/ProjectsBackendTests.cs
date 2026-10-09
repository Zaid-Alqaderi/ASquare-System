using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Projects.Application;
using A.Square.InternalSystem.Projects.Domain;
using A.Square.InternalSystem.TaskManagement.Application;
using A.Square.InternalSystem.TaskManagement.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>
/// Backend for D-041's Projects module Application/Api layer: the list endpoint (the gap that produced "This item
/// no longer exists" for every real Projects page), the extra visibility grant a project member gets on their
/// project's tasks (Board/Calendar tabs), and that the three mutations actually persist a Shared Audit event.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class ProjectsBackendTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Create_persists_project_board_defaults_owner_membership_and_audit_atomically()
    {
        await using var database = _testDatabase.CreateDbContext();
        var creator = await SeedEmployeeAsync(database, "CEO Creator");
        var owner = await SeedEmployeeAsync(database, "Project Owner");
        var commands = new DatabaseProjectsCommandService(database, new SharedAuditEventWriter(database), TimeProvider.System);

        var denied = await commands.CreateAsync(
            Context(owner.Id),
            new ProjectCreateDocument("Denied", null, owner.Id, null, null, null),
            Guid.NewGuid(), TestContext.Current.CancellationToken);
        Assert.IsType<ProjectCreateResult.Denied>(denied);

        var result = await commands.CreateAsync(
            Context(creator.Id, "CEO"),
            new ProjectCreateDocument("  Launch project  ", "  Delivery plan  ", owner.Id, null,
                new DateOnly(2026, 10, 1), new DateOnly(2026, 10, 31)),
            Guid.NewGuid(), TestContext.Current.CancellationToken);

        var created = Assert.IsType<ProjectCreateResult.Success>(result).Project;
        Assert.Equal("Launch project", created.Name);
        Assert.Equal(owner.Id, created.Owner.EmployeeId);
        Assert.Equal(ProjectStatuses.Planning, created.Status);
        var boardId = await database.ProjectBoards.Where(board => board.ProjectId == created.Id)
            .Select(board => board.Id).SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ProjectBoardColumnDefaults.Names,
            await database.ProjectBoardColumns.Where(column => column.BoardId == boardId)
                .OrderBy(column => column.Order).Select(column => column.Name)
                .ToListAsync(TestContext.Current.CancellationToken));
        Assert.True(await database.ProjectMembers.AnyAsync(member => member.ProjectId == created.Id &&
            member.EmployeeId == owner.Id && member.Role == ProjectMemberRoles.Manager,
            TestContext.Current.CancellationToken));
        Assert.True(await database.SharedAuditEvents.AnyAsync(audit => audit.ResourceId == created.Id &&
            audit.ActionCode == ProjectsAuditCodes.ProjectCreated,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task List_shows_every_project_to_ceo_but_only_membership_to_a_plain_employee()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database, "Owner");
        var member = await SeedEmployeeAsync(database, "Member");
        var outsider = await SeedEmployeeAsync(database, "Outsider");
        var project = await SeedProjectAsync(database, owner.Id);
        database.ProjectMembers.Add(new ProjectMember(project.Id, member.Id, ProjectMemberRoles.Member));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var queries = new DatabaseProjectsQueryService(database, new NoLinkedConversation());

        var ceoResult = await queries.ListAsync(
            Context(owner.Id, "CEO"),
            new ProjectListQuery(1, 50, null, null, false),
            TestContext.Current.CancellationToken);
        Assert.Contains(ceoResult.Items, p => p.Id == project.Id);

        var memberResult = await queries.ListAsync(
            Context(member.Id),
            new ProjectListQuery(1, 50, null, null, false),
            TestContext.Current.CancellationToken);
        Assert.Single(memberResult.Items);
        Assert.Equal(project.Id, memberResult.Items[0].Id);
        Assert.Equal(project.DepartmentId, memberResult.Items[0].DepartmentId);
        Assert.Equal(project.ArchivedAt, memberResult.Items[0].ArchivedAt);
        Assert.Equal(owner.Id, memberResult.Items[0].CreatedBy.EmployeeId);

        var outsiderResult = await queries.ListAsync(
            Context(outsider.Id),
            new ProjectListQuery(1, 50, null, null, false),
            TestContext.Current.CancellationToken);
        Assert.Empty(outsiderResult.Items);
    }

    [Fact]
    public async Task A_project_member_sees_the_whole_board_even_without_a_personal_assignment()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database, "Owner");
        var member = await SeedEmployeeAsync(database, "Uninvolved Member");
        var outsider = await SeedEmployeeAsync(database, "Outsider");
        var project = await SeedProjectAsync(database, owner.Id);
        database.ProjectMembers.Add(new ProjectMember(project.Id, member.Id, ProjectMemberRoles.Viewer));

        var task = new TaskItem(
            Guid.NewGuid(),
            "Board task nobody but the owner is assigned to",
            null,
            TaskPriorities.Normal,
            DateTimeOffset.UtcNow.AddDays(3),
            "Etc/UTC",
            owner.Id,
            DateTimeOffset.UtcNow,
            Guid.NewGuid())
        {
            ProjectId = project.Id,
        };
        database.TaskItems.Add(task);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var queries = new DatabaseTaskManagementQueryService(database, TimeProvider.System);

        // The list, scoped to this project, includes the task for the uninvolved member...
        var memberList = await queries.ListAsync(
            Context(member.Id),
            new TaskListQuery(1, 50, false, null, null, null, null, null, null, null, project.Id),
            TestContext.Current.CancellationToken);
        Assert.Contains(memberList.Items, t => t.Id == task.Id);

        // ...and so does GetById.
        var memberGet = await queries.GetByIdAsync(Context(member.Id), task.Id, TestContext.Current.CancellationToken);
        Assert.IsType<TaskGetResult.Success>(memberGet);

        // An outsider gets neither - the grant is scoped to actual project members, not every active employee.
        var outsiderList = await queries.ListAsync(
            Context(outsider.Id),
            new TaskListQuery(1, 50, false, null, null, null, null, null, null, null, project.Id),
            TestContext.Current.CancellationToken);
        Assert.DoesNotContain(outsiderList.Items, t => t.Id == task.Id);

        var outsiderGet = await queries.GetByIdAsync(Context(outsider.Id), task.Id, TestContext.Current.CancellationToken);
        Assert.IsType<TaskGetResult.NotFound>(outsiderGet);

        // An unfiltered list (no projectId) does not widen to every project the caller is merely a member of.
        var memberUnfiltered = await queries.ListAsync(
            Context(member.Id),
            new TaskListQuery(1, 50, false, null, null, null, null, null, null, null, null),
            TestContext.Current.CancellationToken);
        Assert.DoesNotContain(memberUnfiltered.Items, t => t.Id == task.Id);
    }

    [Fact]
    public async Task Rename_remove_member_and_move_card_each_persist_a_shared_audit_event()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database, "Manager Owner");
        var member = await SeedEmployeeAsync(database, "Removable Member");
        var project = await SeedProjectAsync(database, owner.Id);
        database.ProjectMembers.Add(new ProjectMember(project.Id, owner.Id, ProjectMemberRoles.Manager));
        database.ProjectMembers.Add(new ProjectMember(project.Id, member.Id, ProjectMemberRoles.Member));

        var board = new ProjectBoard(Guid.NewGuid(), project.Id);
        database.ProjectBoards.Add(board);
        var columnA = new ProjectBoardColumn(Guid.NewGuid(), board.Id, "Backlog", 0, Guid.NewGuid());
        var columnB = new ProjectBoardColumn(Guid.NewGuid(), board.Id, "Todo", 1, Guid.NewGuid());
        database.ProjectBoardColumns.AddRange(columnA, columnB);

        var task = new TaskItem(
            Guid.NewGuid(),
            "Task to move",
            null,
            TaskPriorities.Normal,
            DateTimeOffset.UtcNow.AddDays(1),
            "Etc/UTC",
            owner.Id,
            DateTimeOffset.UtcNow,
            Guid.NewGuid())
        {
            ProjectId = project.Id,
            ColumnId = columnA.Id,
            Position = 0,
        };
        database.TaskItems.Add(task);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var commands = new DatabaseProjectsCommandService(database, new SharedAuditEventWriter(database), TimeProvider.System);
        var manager = Context(owner.Id);

        var renameResult = await commands.RenameAsync(
            manager,
            project.Id,
            new ProjectRenameDocument("Renamed by test", project.RowVersion),
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        Assert.IsType<ProjectMutationResult.Success>(renameResult);

        var removeResult = await commands.RemoveMemberAsync(
            manager,
            project.Id,
            member.Id,
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        Assert.IsType<ProjectMutationResult.Success>(removeResult);

        var moveResult = await commands.MoveCardAsync(
            manager,
            task.Id,
            new ProjectMoveCardDocument(columnB.Id, 50),
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        Assert.IsType<ProjectMutationResult.Success>(moveResult);

        var events = await database.SharedAuditEvents
            .Where(e => e.ModuleCode == ProjectsAuditCodes.ModuleCode)
            .Select(e => e.ActionCode)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Contains(ProjectsAuditCodes.ProjectRenamed, events);
        Assert.Contains(ProjectsAuditCodes.ProjectMemberRemoved, events);
        Assert.Contains(ProjectsAuditCodes.ProjectCardMoved, events);

        // The removed member no longer shows up in the active roster (soft delete, ix_project_members_active).
        var remaining = await database.ProjectMembers
            .Where(m => m.ProjectId == project.Id)
            .Select(m => m.EmployeeId)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain(member.Id, remaining);
    }

    [Fact]
    public async Task Cancel_archive_and_restore_preserve_project_and_write_audit_events()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database, "Lifecycle Owner");
        var project = await SeedProjectAsync(database, owner.Id);
        database.ProjectMembers.Add(new ProjectMember(project.Id, owner.Id, ProjectMemberRoles.Manager));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        var commands = new DatabaseProjectsCommandService(database, new SharedAuditEventWriter(database), TimeProvider.System);
        var manager = Context(owner.Id);

        Assert.IsType<ProjectMutationResult.Success>(await commands.CancelAsync(
            manager, project.Id, new ProjectLifecycleDocument(project.RowVersion), Guid.NewGuid(),
            TestContext.Current.CancellationToken));
        Assert.Equal(ProjectStatuses.Cancelled, project.Status);

        Assert.IsType<ProjectMutationResult.Success>(await commands.ArchiveAsync(
            manager, project.Id, new ProjectLifecycleDocument(project.RowVersion), Guid.NewGuid(),
            TestContext.Current.CancellationToken));
        Assert.NotNull(project.ArchivedAt);

        Assert.IsType<ProjectMutationResult.Success>(await commands.RestoreAsync(
            manager, project.Id, new ProjectLifecycleDocument(project.RowVersion), Guid.NewGuid(),
            TestContext.Current.CancellationToken));
        Assert.Null(project.ArchivedAt);

        var actionCodes = await database.SharedAuditEvents
            .Where(item => item.ResourceId == project.Id)
            .Select(item => item.ActionCode)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Contains(ProjectsAuditCodes.ProjectCancelled, actionCodes);
        Assert.Contains(ProjectsAuditCodes.ProjectArchived, actionCodes);
        Assert.Contains(ProjectsAuditCodes.ProjectRestored, actionCodes);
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
            "Backend test project",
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
