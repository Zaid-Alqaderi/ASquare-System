using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.VendorDirectory.Application;
using A.Square.InternalSystem.VendorDirectory.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseVendorDirectoryQueryService(InternalSystemDbContext database) : IVendorDirectoryQueryService
{
    public async Task<VendorListResult?> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        VendorListQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!VendorDirectoryAuthorization.CanView(caller))
        {
            return null;
        }

        if (!VendorDirectoryFieldNormalization.TryGetSkipOffset(query.Page, query.PageSize, out var skip, out _))
        {
            return new VendorListResult([], query.Page, query.PageSize, 0);
        }

        var vendors = database.Vendors.AsNoTracking().AsQueryable();
        if (!query.IncludeArchived)
        {
            vendors = vendors.Where(vendor => vendor.ArchivedAt == null);
        }

        var totalCount = await vendors.CountAsync(cancellationToken);
        var items = await vendors
            .OrderBy(vendor => vendor.DisplayName.ToLower())
            .ThenBy(vendor => vendor.Id)
            .Skip(skip)
            .Take(query.PageSize)
            .Select(vendor => new VendorSummaryDto(
                vendor.Id,
                vendor.DisplayName,
                vendor.Category,
                vendor.Status,
                vendor.ArchivedAt != null,
                vendor.ArchivedAt,
                vendor.CreatedAt,
                vendor.UpdatedAt,
                vendor.Contacts.Count(contact => contact.RemovedAt == null),
                vendor.ServiceOfferings.Count(offering => offering.RemovedAt == null),
                vendor.Links.Count(link => link.RemovedAt == null)))
            .ToListAsync(cancellationToken);

        return new VendorListResult(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<VendorGetResult> GetByIdAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid vendorId,
        CancellationToken cancellationToken = default)
    {
        if (!VendorDirectoryAuthorization.CanOpen(caller))
        {
            return new VendorGetResult.NotFound();
        }

        var detail = await VendorDirectoryMapping.LoadDetailAsync(database, vendorId, cancellationToken);
        return detail is null
            ? new VendorGetResult.NotFound()
            : new VendorGetResult.Success(detail);
    }
}
