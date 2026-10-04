using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.VendorDirectory.Application;

public sealed record VendorContactDto(
    Guid Id,
    string FullName,
    string? JobTitle,
    string? Email,
    string? PhoneNumber,
    bool IsPrimary,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record VendorServiceOfferingDto(
    Guid Id,
    string ServiceName,
    string? Description,
    DateTimeOffset CreatedAt);

public sealed record VendorLinkDto(
    Guid Id,
    string LinkType,
    string Url,
    DateTimeOffset CreatedAt);

public sealed record VendorDetailDto(
    Guid Id,
    string DisplayName,
    string Category,
    string? Description,
    string? Address,
    string? InternalNotes,
    string Status,
    bool IsArchived,
    Guid CreatedByEmployeeId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ArchivedAt,
    Guid? ArchivedByEmployeeId,
    Guid RowVersion,
    IReadOnlyList<VendorContactDto> Contacts,
    IReadOnlyList<VendorServiceOfferingDto> ServiceOfferings,
    IReadOnlyList<VendorLinkDto> Links);

/// <summary>
/// List row. Carries no contact, address, notes, service or link content: those need <c>Vendors.Open</c> (D-042)
/// and are read through GET by id.
/// </summary>
public sealed record VendorSummaryDto(
    Guid Id,
    string DisplayName,
    string Category,
    string Status,
    bool IsArchived,
    DateTimeOffset? ArchivedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int ContactCount,
    int ServiceOfferingCount,
    int LinkCount);

public sealed record VendorCapabilitiesDto(bool CanView, bool CanOpen, bool CanManage);

public sealed record VendorListResult(
    IReadOnlyList<VendorSummaryDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record VendorListQuery(
    int Page,
    int PageSize,
    bool IncludeArchived);

public sealed record VendorContactInput(
    Guid? Id,
    string FullName,
    string? JobTitle,
    string? Email,
    string? PhoneNumber,
    bool IsPrimary);

public sealed record VendorServiceOfferingInput(
    Guid? Id,
    string ServiceName,
    string? Description);

public sealed record VendorLinkInput(
    Guid? Id,
    string LinkType,
    string Url);

public sealed record VendorCreateDocument(
    string DisplayName,
    string Category,
    string? Description,
    string? Address,
    string? InternalNotes,
    string Status,
    IReadOnlyList<VendorContactInput> Contacts,
    IReadOnlyList<VendorServiceOfferingInput> ServiceOfferings,
    IReadOnlyList<VendorLinkInput> Links);

public sealed record VendorUpdateDocument(
    Guid RowVersion,
    string DisplayName,
    string Category,
    string? Description,
    string? Address,
    string? InternalNotes,
    string Status,
    IReadOnlyList<VendorContactInput> Contacts,
    IReadOnlyList<VendorServiceOfferingInput> ServiceOfferings,
    IReadOnlyList<VendorLinkInput> Links);

public abstract record VendorCreateResult
{
    public sealed record Success(VendorDetailDto Vendor) : VendorCreateResult;
    public sealed record ValidationFailed(string Detail) : VendorCreateResult;
    public sealed record Denied : VendorCreateResult;
}

public abstract record VendorUpdateResult
{
    public sealed record Success(VendorDetailDto Vendor) : VendorUpdateResult;
    public sealed record ValidationFailed(string Detail) : VendorUpdateResult;
    public sealed record NotFound : VendorUpdateResult;
    public sealed record Denied : VendorUpdateResult;
    public sealed record ConcurrencyConflict : VendorUpdateResult;
}

public abstract record VendorLifecycleResult
{
    public sealed record Success(VendorDetailDto Vendor) : VendorLifecycleResult;
    public sealed record NoOp(VendorDetailDto Vendor) : VendorLifecycleResult;
    public sealed record ValidationFailed(string Detail) : VendorLifecycleResult;
    public sealed record NotFound : VendorLifecycleResult;
    public sealed record Denied : VendorLifecycleResult;
    public sealed record ConcurrencyConflict : VendorLifecycleResult;
}

public abstract record VendorGetResult
{
    public sealed record Success(VendorDetailDto Vendor) : VendorGetResult;
    public sealed record NotFound : VendorGetResult;
}

public interface IVendorDirectoryQueryService
{
    Task<VendorListResult?> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        VendorListQuery query,
        CancellationToken cancellationToken = default);

    Task<VendorGetResult> GetByIdAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid vendorId,
        CancellationToken cancellationToken = default);
}

public interface IVendorDirectoryCommandService
{
    Task<VendorCreateResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        VendorCreateDocument document,
        CancellationToken cancellationToken = default);

    Task<VendorUpdateResult> UpdateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid vendorId,
        VendorUpdateDocument document,
        CancellationToken cancellationToken = default);

    Task<VendorLifecycleResult> ArchiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid vendorId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken = default);

    Task<VendorLifecycleResult> RestoreAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid vendorId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken = default);
}
