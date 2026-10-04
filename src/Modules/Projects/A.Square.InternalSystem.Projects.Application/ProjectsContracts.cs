using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Projects.Application;

public sealed record ProjectPersonRefDto(Guid EmployeeId, string Name, string? Initials);

public sealed record ProjectSummaryDto(
    Guid Id,
    string Name,
    string? Description,
    string Status,
    ProjectPersonRefDto Owner,
    Guid? DepartmentId,
    ProjectPersonRefDto CreatedBy,
    DateOnly? StartDate,
    DateOnly? EndDate,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ArchivedAt,
    Guid RowVersion);

/// <summary>GET /api/v1/projects.</summary>
public sealed record ProjectListResultDto(
    IReadOnlyList<ProjectSummaryDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record ProjectListQuery(
    int Page,
    int PageSize,
    string? Status,
    Guid? DepartmentId,
    bool IncludeArchived);

/// <summary>POST /api/v1/projects body. Identity, status, audit fields, board and row versions are server-owned.</summary>
public sealed record ProjectCreateDocument(
    string Name,
    string? Description,
    Guid OwnerEmployeeId,
    Guid? DepartmentId,
    DateOnly? StartDate,
    DateOnly? EndDate);

public sealed record ProjectMemberSummaryDto(Guid EmployeeId, string Name, string? Initials, string Role);

public sealed record ProjectBoardColumnSummaryDto(Guid Id, string Name, int Order, int TaskCount, Guid RowVersion);

public sealed record ProjectActivityItemDto(
    Guid Id,
    string Kind,
    string Summary,
    ProjectPersonRefDto? Actor,
    DateTimeOffset OccurredAt);

public sealed record ProjectDocSummaryDto(Guid Id, string Title, DateTimeOffset UpdatedAt, ProjectPersonRefDto? UpdatedBy);

public sealed record ProjectFileSummaryDto(Guid Id, string DisplayName, DateTimeOffset UpdatedAt, ProjectPersonRefDto? UploadedBy);

public sealed record ProjectCurrentMemberDto(string Role);

/// <summary>GET /api/v1/projects/{id}/overview.</summary>
/// <param name="CanManage">Computed server-side via the same ProjectsAuthorization.CanManage check the mutation
/// endpoints enforce - CEO/global Administration can manage without a membership row (CurrentMember is null for
/// them), so the frontend must not derive this from CurrentMember.Role alone.</param>
public sealed record ProjectOverviewDto(
    ProjectSummaryDto Project,
    ProjectCurrentMemberDto? CurrentMember,
    bool CanManage,
    IReadOnlyList<ProjectMemberSummaryDto> Members,
    IReadOnlyList<ProjectBoardColumnSummaryDto> BoardColumns,
    IReadOnlyList<ProjectActivityItemDto> RecentActivity,
    IReadOnlyList<ProjectDocSummaryDto> RecentDocs,
    IReadOnlyList<ProjectFileSummaryDto> RecentFiles);

public sealed record ProjectBoardTaskDto(
    Guid Id,
    string Title,
    ProjectPersonRefDto? Assignee,
    DateTimeOffset? DueAt,
    string? Description,
    Guid ColumnId,
    double Position);

public sealed record ProjectBoardColumnDto(
    Guid Id,
    string Name,
    int Order,
    IReadOnlyList<ProjectBoardTaskDto> Tasks,
    Guid RowVersion);

/// <summary>GET /api/v1/projects/{id}/board.</summary>
public sealed record ProjectBoardDto(IReadOnlyList<ProjectBoardColumnDto> Columns);

/// <summary>PATCH /api/v1/projects/board/cards/{taskId}/move body.</summary>
public sealed record ProjectMoveCardDocument(Guid ColumnId, double Position);

/// <summary>GET /api/v1/projects/{id}/docs.</summary>
public sealed record ProjectDocListResultDto(IReadOnlyList<ProjectDocSummaryDto> Items);

/// <summary>GET /api/v1/projects/{id}/files.</summary>
public sealed record ProjectFileListResultDto(IReadOnlyList<ProjectFileSummaryDto> Items);

/// <summary>GET /api/v1/projects/{id}/members.</summary>
public sealed record ProjectMemberListResultDto(IReadOnlyList<ProjectMemberSummaryDto> Items);

/// <summary>GET /api/v1/projects/{id}/chat.</summary>
public sealed record ProjectChatLinkDto(Guid? ConversationId);

/// <summary>PATCH /api/v1/projects/{id}/rename body.</summary>
public sealed record ProjectRenameDocument(string Name, Guid RowVersion);

/// <summary>POST project lifecycle body (cancel/archive/restore).</summary>
public sealed record ProjectLifecycleDocument(Guid RowVersion);

/// <summary>POST /api/v1/projects/{id}/members body.</summary>
public sealed record ProjectAddMemberDocument(Guid EmployeeId, string Role);

/// <summary>POST /api/v1/projects/{id}/board/columns body.</summary>
public sealed record ProjectAddColumnDocument(string Name);

/// <summary>PATCH /api/v1/projects/{id}/board/columns/{columnId} body.</summary>
public sealed record ProjectRenameColumnDocument(string Name, Guid RowVersion);

/// <summary>PATCH /api/v1/projects/{id}/board/columns/reorder body — the full new column-id order, front to back.</summary>
public sealed record ProjectReorderColumnsDocument(IReadOnlyList<Guid> ColumnIds);

/// <summary>Outcome shared by every read-only Projects endpoint: the project (or the resource scoped to it) either
/// exists and is visible to the caller, or it does not — the two are indistinguishable to the caller.</summary>
public abstract record ProjectQueryResult<T>
{
    public sealed record Success(T Value) : ProjectQueryResult<T>;

    public sealed record NotFound : ProjectQueryResult<T>;

    private ProjectQueryResult()
    {
    }
}

/// <summary>Pre-authorization outcome for a mutation, evaluated before the request body is parsed so a parse error
/// can never distinguish a hidden resource from a denied one (mirrors Task Management / Files Repository).</summary>
public abstract record ProjectPreAuthResult
{
    public sealed record Allowed : ProjectPreAuthResult;

    public sealed record NotFound : ProjectPreAuthResult;

    public sealed record Denied : ProjectPreAuthResult;

    private ProjectPreAuthResult()
    {
    }
}

public abstract record ProjectMutationResult
{
    public sealed record Success : ProjectMutationResult;

    public sealed record NotFound : ProjectMutationResult;

    public sealed record Denied : ProjectMutationResult;

    public sealed record ValidationFailed(string Detail) : ProjectMutationResult;

    public sealed record DomainConflict(string Detail) : ProjectMutationResult;

    public sealed record ConcurrencyConflict : ProjectMutationResult;

    private ProjectMutationResult()
    {
    }
}

public abstract record ProjectCreateResult
{
    public sealed record Success(ProjectSummaryDto Project) : ProjectCreateResult;
    public sealed record Denied : ProjectCreateResult;
    public sealed record ValidationFailed(string Detail) : ProjectCreateResult;

    private ProjectCreateResult() { }
}

public enum ProjectMutationKind
{
    Rename,
    Cancel,
    Archive,
    Restore,
    AddMember,
    RemoveMember,
    MoveCard,
    AddColumn,
    RenameColumn,
    ReorderColumns,
    DeleteColumn,
}

/// <summary>Outcome of a single-column mutation (add/rename), which returns the affected column to the caller.</summary>
public abstract record ProjectColumnMutationResult
{
    public sealed record Success(ProjectBoardColumnSummaryDto Column) : ProjectColumnMutationResult;

    public sealed record NotFound : ProjectColumnMutationResult;

    public sealed record Denied : ProjectColumnMutationResult;

    public sealed record ValidationFailed(string Detail) : ProjectColumnMutationResult;

    public sealed record DomainConflict(string Detail) : ProjectColumnMutationResult;

    public sealed record ConcurrencyConflict : ProjectColumnMutationResult;

    private ProjectColumnMutationResult()
    {
    }
}

/// <summary>Outcome of reordering every column on a board at once.</summary>
public abstract record ProjectReorderColumnsResult
{
    public sealed record Success(IReadOnlyList<ProjectBoardColumnSummaryDto> Columns) : ProjectReorderColumnsResult;

    public sealed record NotFound : ProjectReorderColumnsResult;

    public sealed record Denied : ProjectReorderColumnsResult;

    public sealed record ValidationFailed(string Detail) : ProjectReorderColumnsResult;

    private ProjectReorderColumnsResult()
    {
    }
}

public interface IProjectsQueryService
{
    /// <summary>Every project the caller may see: all of them for CEO/global Administration, else only the ones
    /// they hold an active <see cref="A.Square.InternalSystem.Projects.Domain.ProjectMember"/> row on.</summary>
    Task<ProjectListResultDto> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        ProjectListQuery query,
        CancellationToken cancellationToken = default);

    Task<ProjectQueryResult<ProjectOverviewDto>> GetOverviewAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        CancellationToken cancellationToken = default);

    Task<ProjectQueryResult<ProjectBoardDto>> GetBoardAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        CancellationToken cancellationToken = default);

    Task<ProjectQueryResult<ProjectDocListResultDto>> GetDocsAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        CancellationToken cancellationToken = default);

    Task<ProjectQueryResult<ProjectFileListResultDto>> GetFilesAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        CancellationToken cancellationToken = default);

    Task<ProjectQueryResult<ProjectMemberListResultDto>> GetMembersAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        CancellationToken cancellationToken = default);

    Task<ProjectQueryResult<ProjectChatLinkDto>> GetChatAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        CancellationToken cancellationToken = default);
}

public interface IProjectsCommandService
{
    Task<ProjectCreateResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        ProjectCreateDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    /// <summary>Pre-checks rename/removeMember mutations, which are addressed by project id.</summary>
    Task<ProjectPreAuthResult> EvaluateProjectMutationAccessAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectMutationKind kind,
        CancellationToken cancellationToken = default);

    /// <summary>Pre-checks moveCard, which is addressed by task id only (no project id in the route).</summary>
    Task<ProjectPreAuthResult> EvaluateTaskMoveAccessAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        CancellationToken cancellationToken = default);

    Task<ProjectMutationResult> RenameAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectRenameDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<ProjectMutationResult> CancelAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<ProjectMutationResult> ArchiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<ProjectMutationResult> RestoreAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectLifecycleDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<ProjectMutationResult> AddMemberAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectAddMemberDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<ProjectMutationResult> RemoveMemberAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        Guid employeeId,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<ProjectMutationResult> MoveCardAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid taskId,
        ProjectMoveCardDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<ProjectColumnMutationResult> AddColumnAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectAddColumnDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<ProjectColumnMutationResult> RenameColumnAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        Guid columnId,
        ProjectRenameColumnDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<ProjectReorderColumnsResult> ReorderColumnsAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        ProjectReorderColumnsDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<ProjectMutationResult> DeleteColumnAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid projectId,
        Guid columnId,
        Guid correlationId,
        CancellationToken cancellationToken = default);
}
