using A.Square.InternalSystem.Modules.Vendors.Domain;

namespace A.Square.InternalSystem.Modules.Vendors.Application;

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

public sealed record CreateVendorCommand(
    Guid ActorEmployeeId,
    string DisplayName,
    string Category,
    string? Description,
    string? Address,
    string? InternalNotes,
    VendorStatus Status,
    IReadOnlyCollection<VendorContactInput> Contacts,
    IReadOnlyCollection<VendorServiceOfferingInput> ServiceOfferings,
    IReadOnlyCollection<VendorLinkInput> Links,
    Guid CorrelationId);

public sealed record UpdateVendorCommand(
    Guid ActorEmployeeId,
    Guid VendorId,
    long ExpectedRowVersion,
    string DisplayName,
    string Category,
    string? Description,
    string? Address,
    string? InternalNotes,
    VendorStatus Status,
    IReadOnlyCollection<VendorContactInput> Contacts,
    IReadOnlyCollection<VendorServiceOfferingInput> ServiceOfferings,
    IReadOnlyCollection<VendorLinkInput> Links,
    Guid CorrelationId);

public sealed record VendorMutationCommand(
    Guid ActorEmployeeId,
    Guid VendorId,
    long ExpectedRowVersion,
    Guid CorrelationId);

public sealed record VendorSnapshot(
    Guid Id,
    string DisplayName,
    string Category,
    string? Description,
    string? Address,
    string? InternalNotes,
    VendorStatus Status,
    Guid CreatedByEmployeeId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ArchivedAt,
    Guid? ArchivedByEmployeeId,
    long RowVersion,
    IReadOnlyList<VendorContactSnapshot> Contacts,
    IReadOnlyList<VendorServiceOfferingSnapshot> ServiceOfferings,
    IReadOnlyList<VendorLinkSnapshot> Links);

public sealed record VendorContactSnapshot(
    Guid Id,
    string FullName,
    string? JobTitle,
    string? Email,
    string? PhoneNumber,
    bool IsPrimary,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record VendorServiceOfferingSnapshot(
    Guid Id,
    string ServiceName,
    string? Description,
    DateTimeOffset CreatedAt);

public sealed record VendorLinkSnapshot(
    Guid Id,
    string LinkType,
    string Url,
    DateTimeOffset CreatedAt);
