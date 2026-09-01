using System.Security.Cryptography;
using System.Text;

namespace A.Square.InternalApi.Modules.Departments.Application;

public enum ServiceOperationError
{
    None = 0,
    NotFound = 1,
    Validation = 2,
    Conflict = 3,
    DependencyUnavailable = 4,
}

public sealed record ServiceOperationResult<T>(T? Value, ServiceOperationError Error, string? ErrorCode)
{
    public static ServiceOperationResult<T> Success(T value) =>
        new(value, ServiceOperationError.None, null);

    public static ServiceOperationResult<T> Failure(ServiceOperationError error, string errorCode) =>
        new(default, error, errorCode);
}

public sealed record ServiceActorContext(
    Guid TenantId,
    Guid ObjectId,
    Guid CorrelationId,
    string? BusinessRole = null,
    IReadOnlyCollection<Guid>? DepartmentIds = null);

public sealed record InternalServiceRevisionDto(
    Guid RevisionId,
    string Title,
    string Description,
    DateTimeOffset CreatedAt,
    Guid? CreatedByTenantId,
    Guid? CreatedByObjectId);

public sealed record InternalServiceDetailDto(
    Guid Id,
    Guid DepartmentId,
    string Slug,
    string Title,
    string Description,
    bool IsPublished,
    int DisplayOrder,
    bool IsArchived,
    long RowVersion,
    InternalServiceRevisionDto? ActiveDraft,
    InternalServiceRevisionDto? Published,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record InternalServiceListItemDto(
    Guid Id,
    Guid DepartmentId,
    string Slug,
    string Title,
    bool IsPublished,
    int DisplayOrder,
    bool IsArchived,
    long RowVersion,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CreateServiceRootCommand(Guid DepartmentId, string Slug, string Title, string Description, int DisplayOrder);

public sealed record SaveServiceDraftCommand(long ExpectedVersion, string Title, string Description);

public sealed record PublishServiceCommand(long ExpectedVersion, Guid RevisionId);

public sealed record UnpublishServiceCommand(long ExpectedVersion);

public sealed record ArchiveServiceCommand(long ExpectedVersion);

public sealed record RestoreServiceCommand(long ExpectedVersion, Guid RevisionId);

public sealed record InternalServiceCatalogEntryDto(Guid ServiceId, int DisplayOrder);

public sealed record InternalServiceCatalogRevisionDto(
    Guid RevisionId,
    IReadOnlyList<InternalServiceCatalogEntryDto> Entries,
    DateTimeOffset CreatedAt,
    Guid? CreatedByTenantId,
    Guid? CreatedByObjectId);

public sealed record InternalServiceCatalogDto(
    Guid Id,
    Guid DepartmentId,
    long RowVersion,
    bool IsArchived,
    InternalServiceCatalogRevisionDto? ActiveDraft,
    InternalServiceCatalogRevisionDto? Published,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record SaveServiceCatalogDraftCommand(long ExpectedVersion, IReadOnlyList<Guid> ServiceIds);

public sealed record PublishServiceCatalogCommand(long ExpectedVersion, Guid RevisionId);

public interface IServiceManagementService
{
    Task<ServiceOperationResult<InternalServiceCatalogDto>> GetCatalogAsync(
        Guid departmentId,
        ServiceActorContext actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceCatalogDto>> SaveCatalogDraftAsync(
        Guid departmentId,
        SaveServiceCatalogDraftCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceCatalogDto>> PublishCatalogAsync(
        Guid departmentId,
        PublishServiceCatalogCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken);
    Task<ServiceOperationResult<IReadOnlyList<InternalServiceListItemDto>>> ListByDepartmentAsync(
        Guid departmentId,
        ServiceActorContext actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceDetailDto>> GetAsync(
        Guid serviceId,
        ServiceActorContext actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceDetailDto>> CreateRootAsync(
        CreateServiceRootCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceDetailDto>> SaveDraftAsync(
        Guid serviceId,
        SaveServiceDraftCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceDetailDto>> PublishAsync(
        Guid serviceId,
        PublishServiceCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceDetailDto>> UnpublishAsync(
        Guid serviceId,
        UnpublishServiceCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceDetailDto>> ArchiveAsync(
        Guid serviceId,
        ArchiveServiceCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceDetailDto>> RestoreDraftAsync(
        Guid serviceId,
        RestoreServiceCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken);
}

public static class ContentChecksumHelper
{
    public static string Compute(string title, string description)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{title}|{description}"));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

public sealed class UnavailableServiceManagementService : IServiceManagementService
{
    public Task<ServiceOperationResult<InternalServiceCatalogDto>> GetCatalogAsync(Guid departmentId, ServiceActorContext actor, CancellationToken cancellationToken) => Failure<InternalServiceCatalogDto>();
    public Task<ServiceOperationResult<InternalServiceCatalogDto>> SaveCatalogDraftAsync(Guid departmentId, SaveServiceCatalogDraftCommand command, ServiceActorContext actor, CancellationToken cancellationToken) => Failure<InternalServiceCatalogDto>();
    public Task<ServiceOperationResult<InternalServiceCatalogDto>> PublishCatalogAsync(Guid departmentId, PublishServiceCatalogCommand command, ServiceActorContext actor, CancellationToken cancellationToken) => Failure<InternalServiceCatalogDto>();
    public Task<ServiceOperationResult<IReadOnlyList<InternalServiceListItemDto>>> ListByDepartmentAsync(Guid departmentId, ServiceActorContext actor, CancellationToken cancellationToken) => Failure<IReadOnlyList<InternalServiceListItemDto>>();
    public Task<ServiceOperationResult<InternalServiceDetailDto>> GetAsync(Guid serviceId, ServiceActorContext actor, CancellationToken cancellationToken) => Failure<InternalServiceDetailDto>();
    public Task<ServiceOperationResult<InternalServiceDetailDto>> CreateRootAsync(CreateServiceRootCommand command, ServiceActorContext actor, CancellationToken cancellationToken) => Failure<InternalServiceDetailDto>();
    public Task<ServiceOperationResult<InternalServiceDetailDto>> SaveDraftAsync(Guid serviceId, SaveServiceDraftCommand command, ServiceActorContext actor, CancellationToken cancellationToken) => Failure<InternalServiceDetailDto>();
    public Task<ServiceOperationResult<InternalServiceDetailDto>> PublishAsync(Guid serviceId, PublishServiceCommand command, ServiceActorContext actor, CancellationToken cancellationToken) => Failure<InternalServiceDetailDto>();
    public Task<ServiceOperationResult<InternalServiceDetailDto>> UnpublishAsync(Guid serviceId, UnpublishServiceCommand command, ServiceActorContext actor, CancellationToken cancellationToken) => Failure<InternalServiceDetailDto>();
    public Task<ServiceOperationResult<InternalServiceDetailDto>> ArchiveAsync(Guid serviceId, ArchiveServiceCommand command, ServiceActorContext actor, CancellationToken cancellationToken) => Failure<InternalServiceDetailDto>();
    public Task<ServiceOperationResult<InternalServiceDetailDto>> RestoreDraftAsync(Guid serviceId, RestoreServiceCommand command, ServiceActorContext actor, CancellationToken cancellationToken) => Failure<InternalServiceDetailDto>();

    private static Task<ServiceOperationResult<T>> Failure<T>() =>
        Task.FromResult(ServiceOperationResult<T>.Failure(ServiceOperationError.DependencyUnavailable, "ASQ-WEBSITE-SERVICES-MANAGEMENT-UNAVAILABLE"));
}
