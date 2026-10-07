using A.Square.InternalSystem.VendorDirectory.Application;
using A.Square.InternalSystem.VendorDirectory.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

internal static class VendorDirectoryMapping
{
    public static async Task<VendorDetailDto?> LoadDetailAsync(
        InternalSystemDbContext database,
        Guid vendorId,
        CancellationToken cancellationToken)
    {
        var vendor = await database.Vendors
            .AsNoTracking()
            .AsSplitQuery()
            .Include(item => item.Contacts)
            .Include(item => item.ServiceOfferings)
            .Include(item => item.Links)
            .SingleOrDefaultAsync(item => item.Id == vendorId, cancellationToken);
        return vendor is null ? null : Map(vendor);
    }

    public static VendorDetailDto Map(Vendor vendor) =>
        new(
            vendor.Id,
            vendor.OwningDepartmentId,
            vendor.DisplayName,
            vendor.Category,
            vendor.Description,
            vendor.Address,
            vendor.InternalNotes,
            vendor.Status,
            vendor.IsArchived,
            vendor.CreatedByEmployeeId,
            vendor.CreatedAt,
            vendor.UpdatedAt,
            vendor.ArchivedAt,
            vendor.ArchivedByEmployeeId,
            vendor.RowVersion,
            vendor.Contacts
                .Where(contact => contact.IsActive)
                .OrderBy(contact => contact.CreatedAt)
                .ThenBy(contact => contact.Id)
                .Select(contact => new VendorContactDto(
                    contact.Id,
                    contact.FullName,
                    contact.JobTitle,
                    contact.Email,
                    contact.PhoneNumber,
                    contact.IsPrimary,
                    contact.CreatedAt,
                    contact.UpdatedAt))
                .ToArray(),
            vendor.ServiceOfferings
                .Where(offering => offering.IsActive)
                .OrderBy(offering => offering.CreatedAt)
                .ThenBy(offering => offering.Id)
                .Select(offering => new VendorServiceOfferingDto(
                    offering.Id,
                    offering.ServiceName,
                    offering.Description,
                    offering.CreatedAt))
                .ToArray(),
            vendor.Links
                .Where(link => link.IsActive)
                .OrderBy(link => link.CreatedAt)
                .ThenBy(link => link.Id)
                .Select(link => new VendorLinkDto(link.Id, link.LinkType, link.Url, link.CreatedAt))
                .ToArray());
}
