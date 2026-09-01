using A.Square.InternalSystem.Modules.Vendors.Application;
using A.Square.InternalSystem.Modules.Vendors.Domain;

namespace A.Square.InternalSystem.Modules.Vendors.Api;

public sealed record VendorResponse(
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
    IReadOnlyList<VendorContactResponse> Contacts,
    IReadOnlyList<VendorServiceOfferingResponse> ServiceOfferings,
    IReadOnlyList<VendorLinkResponse> Links);

public sealed record VendorContactResponse(
    Guid Id,
    string FullName,
    string? JobTitle,
    string? Email,
    string? PhoneNumber,
    bool IsPrimary,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record VendorServiceOfferingResponse(
    Guid Id,
    string ServiceName,
    string? Description,
    DateTimeOffset CreatedAt);

public sealed record VendorLinkResponse(
    Guid Id,
    string LinkType,
    string Url,
    DateTimeOffset CreatedAt);

public static class VendorResponseMapper
{
    public static VendorResponse Map(VendorSnapshot vendor) =>
        new(
            vendor.Id,
            vendor.DisplayName,
            vendor.Category,
            vendor.Description,
            vendor.Address,
            vendor.InternalNotes,
            vendor.Status,
            vendor.CreatedByEmployeeId,
            vendor.CreatedAt,
            vendor.UpdatedAt,
            vendor.ArchivedAt,
            vendor.ArchivedByEmployeeId,
            vendor.RowVersion,
            vendor.Contacts.Select(Map).ToArray(),
            vendor.ServiceOfferings.Select(Map).ToArray(),
            vendor.Links.Select(Map).ToArray());

    private static VendorContactResponse Map(VendorContactSnapshot contact) =>
        new(contact.Id, contact.FullName, contact.JobTitle, contact.Email, contact.PhoneNumber, contact.IsPrimary, contact.CreatedAt, contact.UpdatedAt);

    private static VendorServiceOfferingResponse Map(VendorServiceOfferingSnapshot offering) =>
        new(offering.Id, offering.ServiceName, offering.Description, offering.CreatedAt);

    private static VendorLinkResponse Map(VendorLinkSnapshot link) =>
        new(link.Id, link.LinkType, link.Url, link.CreatedAt);
}
