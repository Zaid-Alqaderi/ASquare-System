namespace A.Square.InternalApi.Modules.Careers.Application;

public enum CareerOpportunityOperationError
{
    None = 0,
    NotFound = 1,
    Validation = 2,
    Conflict = 3,
    DependencyUnavailable = 4,
}

public sealed record CareerOpportunityOperationResult<T>(T? Value, CareerOpportunityOperationError Error, string? ErrorCode)
{
    public static CareerOpportunityOperationResult<T> Success(T value) =>
        new(value, CareerOpportunityOperationError.None, null);

    public static CareerOpportunityOperationResult<T> Failure(CareerOpportunityOperationError error, string errorCode) =>
        new(default, error, errorCode);
}

public sealed record CareerOpportunityActorContext(
    Guid TenantId,
    Guid ObjectId,
    string Name,
    string? CorrelationId,
    string? BusinessRole = null,
    IReadOnlyCollection<Guid>? DepartmentIds = null)
{
    public string Subject => ObjectId.ToString("D");
}

public sealed record InternalCareerOpportunityDetailDto(
    Guid Id,
    Guid DepartmentId,
    string Title,
    string Slug,
    string Summary,
    string Description,
    string EngagementType,
    string Status,
    DateTimeOffset? PublishedAt,
    DateTimeOffset? Deadline,
    int DisplayOrder,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version);

public sealed record CreateCareerOpportunityCommand(
    Guid DepartmentId,
    string Title,
    string Slug,
    string Summary,
    string Description,
    string EngagementType,
    DateTimeOffset? Deadline,
    int DisplayOrder);

public sealed record UpdateCareerOpportunityCommand(
    long ExpectedVersion,
    Guid DepartmentId,
    string Title,
    string Slug,
    string Summary,
    string Description,
    string EngagementType,
    DateTimeOffset? Deadline,
    int DisplayOrder);

public sealed record OpenCareerOpportunityCommand(long ExpectedVersion);

public sealed record CloseCareerOpportunityCommand(long ExpectedVersion);

public sealed record ArchiveCareerOpportunityCommand(long ExpectedVersion);

public sealed record InternalCareerOpportunityListItemDto(
    Guid Id,
    Guid DepartmentId,
    string Title,
    string Slug,
    string EngagementType,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    long Version);

public sealed record InternalCareerOpportunityPageDto(
    IReadOnlyList<InternalCareerOpportunityListItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed class UnavailableCareerOpportunityManagementService : ICareerOpportunityManagementService
{
    public Task<CareerOpportunityOperationResult<InternalCareerOpportunityPageDto>> ListAsync(int page, int pageSize, Guid? departmentId, CareerOpportunityActorContext actor, CancellationToken cancellationToken) => Failure<InternalCareerOpportunityPageDto>();
    public Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> GetAsync(Guid opportunityId, CareerOpportunityActorContext actor, CancellationToken cancellationToken) => Failure<InternalCareerOpportunityDetailDto>();
    public Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> CreateAsync(CreateCareerOpportunityCommand command, CareerOpportunityActorContext actor, CancellationToken cancellationToken) => Failure<InternalCareerOpportunityDetailDto>();
    public Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> UpdateAsync(Guid opportunityId, UpdateCareerOpportunityCommand command, CareerOpportunityActorContext actor, CancellationToken cancellationToken) => Failure<InternalCareerOpportunityDetailDto>();
    public Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> OpenAsync(Guid opportunityId, OpenCareerOpportunityCommand command, CareerOpportunityActorContext actor, CancellationToken cancellationToken) => Failure<InternalCareerOpportunityDetailDto>();
    public Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> CloseAsync(Guid opportunityId, CloseCareerOpportunityCommand command, CareerOpportunityActorContext actor, CancellationToken cancellationToken) => Failure<InternalCareerOpportunityDetailDto>();
    public Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> ArchiveAsync(Guid opportunityId, ArchiveCareerOpportunityCommand command, CareerOpportunityActorContext actor, CancellationToken cancellationToken) => Failure<InternalCareerOpportunityDetailDto>();

    private static Task<CareerOpportunityOperationResult<T>> Failure<T>() =>
        Task.FromResult(CareerOpportunityOperationResult<T>.Failure(CareerOpportunityOperationError.DependencyUnavailable, "ASQ-WEBSITE-CAREERS-MANAGEMENT-UNAVAILABLE"));
}

public interface ICareerOpportunityManagementService
{
    Task<CareerOpportunityOperationResult<InternalCareerOpportunityPageDto>> ListAsync(
        int page,
        int pageSize,
        Guid? departmentId,
        CareerOpportunityActorContext actor,
        CancellationToken cancellationToken);

    Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> GetAsync(
        Guid opportunityId,
        CareerOpportunityActorContext actor,
        CancellationToken cancellationToken);

    Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> CreateAsync(
        CreateCareerOpportunityCommand command,
        CareerOpportunityActorContext actor,
        CancellationToken cancellationToken);

    Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> UpdateAsync(
        Guid opportunityId,
        UpdateCareerOpportunityCommand command,
        CareerOpportunityActorContext actor,
        CancellationToken cancellationToken);

    Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> OpenAsync(
        Guid opportunityId,
        OpenCareerOpportunityCommand command,
        CareerOpportunityActorContext actor,
        CancellationToken cancellationToken);

    Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> CloseAsync(
        Guid opportunityId,
        CloseCareerOpportunityCommand command,
        CareerOpportunityActorContext actor,
        CancellationToken cancellationToken);

    Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> ArchiveAsync(
        Guid opportunityId,
        ArchiveCareerOpportunityCommand command,
        CareerOpportunityActorContext actor,
        CancellationToken cancellationToken);
}
