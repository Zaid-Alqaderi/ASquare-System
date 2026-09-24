using System.Security.Cryptography;
using System.Text;

namespace A.Square.InternalSystem.Website.Submissions.Application.ServiceManagement;

public enum ServiceOperationError
{
    None = 0,
    NotFound = 1,
    Validation = 2,
    Conflict = 3,
    DependencyUnavailable = 4,
    Forbidden = 5,
}

public sealed record ServiceOperationResult<T>(T? Value, ServiceOperationError Error, string? ErrorCode)
{
    public static ServiceOperationResult<T> Success(T value) =>
        new(value, ServiceOperationError.None, null);

    public static ServiceOperationResult<T> Failure(ServiceOperationError error, string errorCode) =>
        new(default, error, errorCode);
}

public sealed record ServiceActor(Guid EmployeeId, Guid CorrelationId);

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

public sealed record CreateServiceRootCommand(
    Guid DepartmentId,
    string Slug,
    string Title,
    string Description,
    int DisplayOrder);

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

/// <summary>
/// Write path for the Services-owned tables. Callers are responsible for authorizing the actor
/// (for example Organization's department-scoped CEO / HeadOfDepartment check) before invoking it.
/// </summary>
public interface IServiceManagementCommands
{
    Task<ServiceOperationResult<InternalServiceDetailDto>> CreateRootAsync(
        CreateServiceRootCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceDetailDto>> SaveDraftAsync(
        Guid serviceId,
        SaveServiceDraftCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceDetailDto>> PublishAsync(
        Guid serviceId,
        PublishServiceCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceDetailDto>> UnpublishAsync(
        Guid serviceId,
        UnpublishServiceCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceDetailDto>> ArchiveAsync(
        Guid serviceId,
        ArchiveServiceCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceDetailDto>> RestoreDraftAsync(
        Guid serviceId,
        RestoreServiceCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceCatalogDto>> SaveCatalogDraftAsync(
        Guid departmentId,
        SaveServiceCatalogDraftCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceCatalogDto>> PublishCatalogAsync(
        Guid departmentId,
        PublishServiceCatalogCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken);
}

public interface IServiceManagementQueries
{
    Task<ServiceOperationResult<IReadOnlyList<InternalServiceListItemDto>>> ListByDepartmentAsync(
        Guid departmentId,
        ServiceActor actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceDetailDto>> GetAsync(
        Guid serviceId,
        ServiceActor actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<InternalServiceCatalogDto>> GetCatalogAsync(
        Guid departmentId,
        ServiceActor actor,
        CancellationToken cancellationToken);
}

public static class ServiceContentChecksum
{
    public static string Compute(params string[] parts)
    {
        var payload = string.Join('\n', parts);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    public static string ForService(string title, string description) =>
        Compute(title, description);

    public static string ForCatalog(IReadOnlyList<Guid> serviceIds) =>
        Compute(serviceIds.Select(id => id.ToString("D")).ToArray());
}
