using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Vendors.Application;
using A.Square.InternalSystem.Modules.Vendors.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Modules.Vendors.Infrastructure;

public sealed class EfVendorRepository : IVendorRepository
{
    private readonly InternalSystemDbContext _dbContext;

    public EfVendorRepository(InternalSystemDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<IReadOnlyList<VendorSnapshot>> ListAsync(
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        var query = Query();
        if (!includeArchived)
        {
            query = query.Where(vendor => vendor.Status != VendorStatus.Archived);
        }

        var vendors = await query
            .OrderBy(vendor => vendor.DisplayName)
            .ThenBy(vendor => vendor.Id)
            .ToListAsync(cancellationToken);
        return vendors.Select(Map).ToArray();
    }

    public async Task<VendorSnapshot?> GetAsync(Guid vendorId, CancellationToken cancellationToken)
    {
        var vendor = await Query()
            .SingleOrDefaultAsync(item => item.Id == vendorId, cancellationToken);
        return vendor is null ? null : Map(vendor);
    }

    public async Task CreateAsync(
        Vendor vendor,
        IReadOnlyCollection<VendorContact> contacts,
        IReadOnlyCollection<VendorServiceOffering> serviceOfferings,
        IReadOnlyCollection<VendorLink> links,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        _dbContext.Vendors.Add(vendor);
        _dbContext.VendorContacts.AddRange(contacts);
        _dbContext.VendorServiceOfferings.AddRange(serviceOfferings);
        _dbContext.VendorLinks.AddRange(links);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(
        Guid vendorId,
        long expectedRowVersion,
        Vendor vendorValues,
        IReadOnlyCollection<VendorContact> contacts,
        IReadOnlyCollection<VendorServiceOffering> serviceOfferings,
        IReadOnlyCollection<VendorLink> links,
        DateTimeOffset updatedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var vendor = await Query(tracked: true)
            .SingleOrDefaultAsync(item => item.Id == vendorId, cancellationToken)
            ?? throw new VendorNotFoundException();
        SetOriginalRowVersion(vendor, expectedRowVersion);
        vendor.Update(
            vendorValues.DisplayName,
            vendorValues.Category,
            vendorValues.Description,
            vendorValues.Address,
            vendorValues.InternalNotes,
            vendorValues.Status,
            updatedAt);
        SyncContacts(vendor, contacts, updatedAt);
        SyncOfferings(vendor, serviceOfferings);
        SyncLinks(vendor, links);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task ArchiveAsync(
        Guid vendorId,
        long expectedRowVersion,
        Guid archivedByEmployeeId,
        DateTimeOffset archivedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var vendor = await GetTrackedAsync(vendorId, cancellationToken);
        SetOriginalRowVersion(vendor, expectedRowVersion);
        vendor.Archive(archivedByEmployeeId, archivedAt);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task RestoreAsync(
        Guid vendorId,
        long expectedRowVersion,
        DateTimeOffset restoredAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var vendor = await GetTrackedAsync(vendorId, cancellationToken);
        SetOriginalRowVersion(vendor, expectedRowVersion);
        vendor.Restore(restoredAt);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    private IQueryable<Vendor> Query(bool tracked = false)
    {
        var query = _dbContext.Vendors
            .Include(vendor => vendor.Contacts)
            .Include(vendor => vendor.ServiceOfferings)
            .Include(vendor => vendor.Links)
            .AsSplitQuery();
        return tracked ? query : query.AsNoTracking();
    }

    private async Task<Vendor> GetTrackedAsync(Guid vendorId, CancellationToken cancellationToken) =>
        await Query(tracked: true)
            .SingleOrDefaultAsync(vendor => vendor.Id == vendorId, cancellationToken)
        ?? throw new VendorNotFoundException();

    private void SyncContacts(Vendor vendor, IReadOnlyCollection<VendorContact> requested, DateTimeOffset updatedAt)
    {
        var existing = vendor.Contacts.ToDictionary(contact => contact.Id);
        var retained = new HashSet<Guid>();
        foreach (var contact in requested)
        {
            if (contact.Id == Guid.Empty)
            {
                _dbContext.VendorContacts.Add(new VendorContact(
                    Guid.NewGuid(),
                    vendor.Id,
                    contact.FullName,
                    contact.JobTitle,
                    contact.Email,
                    contact.PhoneNumber,
                    contact.IsPrimary,
                    updatedAt));
                continue;
            }

            if (!existing.TryGetValue(contact.Id, out var current))
            {
                throw new VendorValidationException("A vendor contact id does not belong to this vendor.");
            }

            if (!retained.Add(contact.Id))
            {
                throw new VendorValidationException("A vendor contact cannot be supplied more than once.");
            }

            current.Update(contact.FullName, contact.JobTitle, contact.Email, contact.PhoneNumber, contact.IsPrimary, updatedAt);
        }

        foreach (var contact in existing.Values.Where(contact => !retained.Contains(contact.Id)))
        {
            _dbContext.VendorContacts.Remove(contact);
        }
    }

    private void SyncOfferings(Vendor vendor, IReadOnlyCollection<VendorServiceOffering> requested)
    {
        var existing = vendor.ServiceOfferings.ToDictionary(offering => offering.Id);
        var retained = new HashSet<Guid>();
        foreach (var offering in requested)
        {
            if (offering.Id == Guid.Empty)
            {
                _dbContext.VendorServiceOfferings.Add(new VendorServiceOffering(
                    Guid.NewGuid(), vendor.Id, offering.ServiceName, offering.Description, vendor.UpdatedAt));
                continue;
            }

            if (!existing.TryGetValue(offering.Id, out var current))
            {
                throw new VendorValidationException("A vendor service offering id does not belong to this vendor.");
            }

            if (!retained.Add(offering.Id))
            {
                throw new VendorValidationException("A vendor service offering cannot be supplied more than once.");
            }

            current.Update(offering.ServiceName, offering.Description);
        }

        foreach (var offering in existing.Values.Where(offering => !retained.Contains(offering.Id)))
        {
            _dbContext.VendorServiceOfferings.Remove(offering);
        }
    }

    private void SyncLinks(Vendor vendor, IReadOnlyCollection<VendorLink> requested)
    {
        var existing = vendor.Links.ToDictionary(link => link.Id);
        var retained = new HashSet<Guid>();
        foreach (var link in requested)
        {
            if (link.Id == Guid.Empty)
            {
                _dbContext.VendorLinks.Add(new VendorLink(
                    Guid.NewGuid(), vendor.Id, link.LinkType, link.Url, vendor.UpdatedAt));
                continue;
            }

            if (!existing.TryGetValue(link.Id, out var current))
            {
                throw new VendorValidationException("A vendor link id does not belong to this vendor.");
            }

            if (!retained.Add(link.Id))
            {
                throw new VendorValidationException("A vendor link cannot be supplied more than once.");
            }

            current.Update(link.LinkType, link.Url);
        }

        foreach (var link in existing.Values.Where(link => !retained.Contains(link.Id)))
        {
            _dbContext.VendorLinks.Remove(link);
        }
    }

    private static VendorSnapshot Map(Vendor vendor) =>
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
            vendor.Contacts
                .OrderBy(contact => contact.CreatedAt)
                .ThenBy(contact => contact.Id)
                .Select(contact => new VendorContactSnapshot(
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
                .OrderBy(offering => offering.CreatedAt)
                .ThenBy(offering => offering.Id)
                .Select(offering => new VendorServiceOfferingSnapshot(
                    offering.Id,
                    offering.ServiceName,
                    offering.Description,
                    offering.CreatedAt))
                .ToArray(),
            vendor.Links
                .OrderBy(link => link.CreatedAt)
                .ThenBy(link => link.Id)
                .Select(link => new VendorLinkSnapshot(link.Id, link.LinkType, link.Url, link.CreatedAt))
                .ToArray());

    private void SetOriginalRowVersion(Vendor vendor, long expectedRowVersion) =>
        _dbContext.Entry(vendor).Property(item => item.RowVersion).OriginalValue = expectedRowVersion;

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new VendorConcurrencyException();
        }
        catch (DbUpdateException)
        {
            throw new VendorDependencyUnavailableException("Vendor persistence rejected the requested operation.");
        }
    }
}
