using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.Projects.Application;
using A.Square.InternalSystem.Projects.Domain;
using A.Square.InternalSystem.TaskManagement.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseProjectsQueryService(
    InternalSystemDbContext database,
    IChatProjectConversationDirectory chatConversations) : IProjectsQueryService
{
    private const int RecentItemCount = 5;

    public async Task<ProjectListResultDto> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        ProjectListQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var projectsQuery = database.Projects.AsNoTracking().AsQueryable();
        if (!ProjectsAuthorization.IsCeoOrGlobalAdministration(caller))
        {
            var memberProjectIds = await database.ProjectMembers
                .AsNoTracking()
                .Where(member => member.EmployeeId == caller.EmployeeId)
                .Select(member => member.ProjectId)
                .ToListAsync(cancellationToken);
            projectsQuery = projectsQuery.Where(project => memberProjectIds.Contains(project.Id));
        }

        if (query.Status is not null)
        {
            projectsQuery = projectsQuery.Where(project => project.Status == query.Status);
        }

        if (query.DepartmentId is Guid departmentId)
        {
            projectsQuery = projectsQuery.Where(project => project.DepartmentId == departmentId);
        }

        if (!query.IncludeArchived)
        {
            projectsQuery = projectsQuery.Where(project => project.ArchivedAt == null);
        }

        var totalCount = await projectsQuery.CountAsync(cancellationToken);
        var pageItems = await projectsQuery
            .OrderByDescending(project => project.CreatedAt)
            .ThenBy(project => project.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var employeeIds = new HashSet<Guid>(pageItems.Select(project => project.OwnerId));
        employeeIds.UnionWith(pageItems.Select(project => project.CreatedBy));
        var names = await LoadNamesAsync(employeeIds, cancellationToken);

        var items = pageItems.Select(project => MapProjectSummary(project, names)).ToArray();
        return new ProjectListResultDto(items, page, pageSize, totalCount);
    }

    public async Task<ProjectQueryResult<ProjectOverviewDto>> GetOverviewAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        var project = await database.Projects.AsNoTracking().SingleOrDefaultAsync(p => p.Id == projectId, cancellationToken);
        if (project is null)
        {
            return new ProjectQueryResult<ProjectOverviewDto>.NotFound();
        }

        var membership = await FindMembershipAsync(caller.EmployeeId, projectId, cancellationToken);
        if (!ProjectsAuthorization.CanView(caller, membership))
        {
            return new ProjectQueryResult<ProjectOverviewDto>.NotFound();
        }

        var members = await database.ProjectMembers
            .AsNoTracking()
            .Where(member => member.ProjectId == projectId)
            .ToListAsync(cancellationToken);

        var board = await database.ProjectBoards
            .AsNoTracking()
            .SingleOrDefaultAsync(b => b.ProjectId == projectId, cancellationToken);

        List<ProjectBoardColumnSummaryDto> boardColumns = [];
        if (board is not null)
        {
            var columns = await database.ProjectBoardColumns
                .AsNoTracking()
                .Where(column => column.BoardId == board.Id)
                .OrderBy(column => column.Order)
                .ToListAsync(cancellationToken);

            var taskCounts = await database.TaskItems
                .AsNoTracking()
                .Where(task => task.ProjectId == projectId && task.ColumnId != null && task.ArchivedAt == null && task.CancelledAt == null)
                .GroupBy(task => task.ColumnId!.Value)
                .Select(group => new { ColumnId = group.Key, Count = group.Count() })
                .ToListAsync(cancellationToken);
            var countsByColumn = taskCounts.ToDictionary(entry => entry.ColumnId, entry => entry.Count);

            boardColumns = columns
                .Select(column => new ProjectBoardColumnSummaryDto(
                    column.Id,
                    column.Name,
                    column.Order,
                    countsByColumn.GetValueOrDefault(column.Id),
                    column.RowVersion))
                .ToList();
        }

        var recentDocs = await database.ProjectDocs
            .AsNoTracking()
            .Where(doc => doc.ProjectId == projectId)
            .OrderByDescending(doc => doc.UpdatedAt)
            .Take(RecentItemCount)
            .ToListAsync(cancellationToken);

        var recentFiles = await database.RepositoryFiles
            .AsNoTracking()
            .Where(file => file.ProjectId == projectId && file.ArchivedAt == null)
            .OrderByDescending(file => file.UpdatedAt)
            .Take(RecentItemCount)
            .ToListAsync(cancellationToken);

        var employeeIds = new HashSet<Guid>(members.Select(member => member.EmployeeId)) { project.OwnerId };
        employeeIds.UnionWith(recentDocs.Select(doc => doc.CreatedBy));
        employeeIds.UnionWith(recentFiles.Select(file => file.OwnerEmployeeId));
        var names = await LoadNamesAsync(employeeIds, cancellationToken);

        var overview = new ProjectOverviewDto(
            MapProjectSummary(project, names),
            membership is null ? null : new ProjectCurrentMemberDto(membership.Role),
            ProjectsAuthorization.CanManage(caller, membership),
            members.Select(member => MapMember(member, names)).ToArray(),
            boardColumns,
            [],
            recentDocs.Select(doc => MapDoc(doc, names)).ToArray(),
            recentFiles.Select(file => MapFile(file, names)).ToArray());

        return new ProjectQueryResult<ProjectOverviewDto>.Success(overview);
    }

    public async Task<ProjectQueryResult<ProjectBoardDto>> GetBoardAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        var visible = await CanViewProjectAsync(caller, projectId, cancellationToken);
        if (!visible)
        {
            return new ProjectQueryResult<ProjectBoardDto>.NotFound();
        }

        var board = await database.ProjectBoards
            .AsNoTracking()
            .SingleOrDefaultAsync(b => b.ProjectId == projectId, cancellationToken);
        if (board is null)
        {
            return new ProjectQueryResult<ProjectBoardDto>.Success(new ProjectBoardDto([]));
        }

        var columns = await database.ProjectBoardColumns
            .AsNoTracking()
            .Where(column => column.BoardId == board.Id)
            .OrderBy(column => column.Order)
            .ToListAsync(cancellationToken);

        var tasks = await database.TaskItems
            .AsNoTracking()
            .Include(task => task.Assignments)
            .Where(task => task.ProjectId == projectId && task.ColumnId != null && task.ArchivedAt == null && task.CancelledAt == null)
            .ToListAsync(cancellationToken);

        var assigneeIds = tasks
            .Select(FirstAssigneeId)
            .Where(id => id is not null)
            .Select(id => id!.Value);
        var names = await LoadNamesAsync(assigneeIds, cancellationToken);

        var tasksByColumn = tasks
            .Where(task => task.ColumnId is not null)
            .GroupBy(task => task.ColumnId!.Value)
            .ToDictionary(group => group.Key, group => group.OrderBy(task => task.Position ?? 0).ToArray());

        var columnDtos = columns
            .Select(column => new ProjectBoardColumnDto(
                column.Id,
                column.Name,
                column.Order,
                tasksByColumn.GetValueOrDefault(column.Id, [])
                    .Select(task => MapBoardTask(task, names))
                    .ToArray(),
                column.RowVersion))
            .ToArray();

        return new ProjectQueryResult<ProjectBoardDto>.Success(new ProjectBoardDto(columnDtos));
    }

    public async Task<ProjectQueryResult<ProjectDocListResultDto>> GetDocsAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        var visible = await CanViewProjectAsync(caller, projectId, cancellationToken);
        if (!visible)
        {
            return new ProjectQueryResult<ProjectDocListResultDto>.NotFound();
        }

        var docs = await database.ProjectDocs
            .AsNoTracking()
            .Where(doc => doc.ProjectId == projectId)
            .OrderByDescending(doc => doc.UpdatedAt)
            .ToListAsync(cancellationToken);

        var names = await LoadNamesAsync(docs.Select(doc => doc.CreatedBy), cancellationToken);
        return new ProjectQueryResult<ProjectDocListResultDto>.Success(
            new ProjectDocListResultDto(docs.Select(doc => MapDoc(doc, names)).ToArray()));
    }

    public async Task<ProjectQueryResult<ProjectFileListResultDto>> GetFilesAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        var visible = await CanViewProjectAsync(caller, projectId, cancellationToken);
        if (!visible)
        {
            return new ProjectQueryResult<ProjectFileListResultDto>.NotFound();
        }

        var files = await database.RepositoryFiles
            .AsNoTracking()
            .Where(file => file.ProjectId == projectId && file.ArchivedAt == null)
            .OrderByDescending(file => file.UpdatedAt)
            .ToListAsync(cancellationToken);

        var names = await LoadNamesAsync(files.Select(file => file.OwnerEmployeeId), cancellationToken);
        return new ProjectQueryResult<ProjectFileListResultDto>.Success(
            new ProjectFileListResultDto(files.Select(file => MapFile(file, names)).ToArray()));
    }

    public async Task<ProjectQueryResult<ProjectMemberListResultDto>> GetMembersAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        var visible = await CanViewProjectAsync(caller, projectId, cancellationToken);
        if (!visible)
        {
            return new ProjectQueryResult<ProjectMemberListResultDto>.NotFound();
        }

        var members = await database.ProjectMembers
            .AsNoTracking()
            .Where(member => member.ProjectId == projectId)
            .ToListAsync(cancellationToken);

        var names = await LoadNamesAsync(members.Select(member => member.EmployeeId), cancellationToken);
        return new ProjectQueryResult<ProjectMemberListResultDto>.Success(
            new ProjectMemberListResultDto(members.Select(member => MapMember(member, names)).ToArray()));
    }

    public async Task<ProjectQueryResult<ProjectChatLinkDto>> GetChatAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        var visible = await CanViewProjectAsync(caller, projectId, cancellationToken);
        if (!visible)
        {
            return new ProjectQueryResult<ProjectChatLinkDto>.NotFound();
        }

        var conversationId = await chatConversations.GetGroupConversationIdAsync(projectId, cancellationToken);
        return new ProjectQueryResult<ProjectChatLinkDto>.Success(new ProjectChatLinkDto(conversationId));
    }

    private async Task<bool> CanViewProjectAsync(CurrentEmployeeAuthorizationContext caller, Guid projectId, CancellationToken cancellationToken)
    {
        var exists = await database.Projects.AsNoTracking().AnyAsync(p => p.Id == projectId, cancellationToken);
        if (!exists)
        {
            return false;
        }

        var membership = await FindMembershipAsync(caller.EmployeeId, projectId, cancellationToken);
        return ProjectsAuthorization.CanView(caller, membership);
    }

    private Task<ProjectMember?> FindMembershipAsync(Guid employeeId, Guid projectId, CancellationToken cancellationToken) =>
        database.ProjectMembers
            .AsNoTracking()
            .SingleOrDefaultAsync(member => member.ProjectId == projectId && member.EmployeeId == employeeId, cancellationToken);

    private async Task<Dictionary<Guid, string>> LoadNamesAsync(IEnumerable<Guid> employeeIds, CancellationToken cancellationToken)
    {
        var ids = employeeIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return [];
        }

        return await database.Employees
            .AsNoTracking()
            .Where(employee => ids.Contains(employee.Id))
            .ToDictionaryAsync(employee => employee.Id, employee => employee.DisplayName, cancellationToken);
    }

    private static Guid? FirstAssigneeId(TaskItem task) =>
        task.Assignments.OrderBy(assignment => assignment.AssignedAt).FirstOrDefault()?.AssigneeEmployeeId;

    private static ProjectPersonRefDto MapPersonRef(Guid employeeId, IReadOnlyDictionary<Guid, string> names)
    {
        var name = names.GetValueOrDefault(employeeId, "Unknown");
        return new ProjectPersonRefDto(employeeId, name, ComputeInitials(name));
    }

    /// <summary>First letter of up to the first two words of the display name, e.g. "Jane Doe" -> "JD". Null for a
    /// name with no letters at all (the "Unknown" fallback still produces "U", which is fine as a placeholder).</summary>
    private static string? ComputeInitials(string name)
    {
        var initials = name
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2)
            .Select(word => char.ToUpperInvariant(word[0]))
            .ToArray();
        return initials.Length == 0 ? null : new string(initials);
    }

    private static ProjectSummaryDto MapProjectSummary(Project project, IReadOnlyDictionary<Guid, string> names) =>
        new(
            project.Id,
            project.Name,
            project.Description,
            project.Status,
            MapPersonRef(project.OwnerId, names),
            project.DepartmentId,
            MapPersonRef(project.CreatedBy, names),
            project.StartDate,
            project.EndDate,
            project.CreatedAt,
            project.ArchivedAt,
            project.RowVersion);

    private static ProjectMemberSummaryDto MapMember(ProjectMember member, IReadOnlyDictionary<Guid, string> names) =>
        new(member.EmployeeId, names.GetValueOrDefault(member.EmployeeId, "Unknown"), null, member.Role);

    private static ProjectDocSummaryDto MapDoc(ProjectDoc doc, IReadOnlyDictionary<Guid, string> names) =>
        new(doc.Id, doc.Title, doc.UpdatedAt, MapPersonRef(doc.CreatedBy, names));

    private static ProjectFileSummaryDto MapFile(RepositoryFile file, IReadOnlyDictionary<Guid, string> names) =>
        new(file.Id, file.DisplayName, file.UpdatedAt, MapPersonRef(file.OwnerEmployeeId, names));

    private static ProjectBoardTaskDto MapBoardTask(TaskItem task, IReadOnlyDictionary<Guid, string> names)
    {
        var assigneeId = FirstAssigneeId(task);
        return new ProjectBoardTaskDto(
            task.Id,
            task.Title,
            assigneeId is null ? null : MapPersonRef(assigneeId.Value, names),
            task.DeadlineAt,
            task.Description,
            task.ColumnId!.Value,
            task.Position ?? 0);
    }
}
