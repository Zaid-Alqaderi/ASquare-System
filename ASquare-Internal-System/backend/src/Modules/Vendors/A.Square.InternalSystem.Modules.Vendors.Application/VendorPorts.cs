using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Vendors.Domain;

namespace A.Square.InternalSystem.Modules.Vendors.Application;

public sealed record VendorAuthorizationSnapshot(
    Guid EmployeeId,
    bool IsActive,
    bool IsCeo,
    bool IsEventsHead,
    bool IsEventsEmployee,
    bool IsAdministrationCommitteeMember)
{
    public bool CanView => IsActive && (IsCeo || IsEventsEmployee || IsAdministrationCommitteeMember);

    public bool CanManage => IsActive && (IsCeo || IsEventsHead);
}

public interface IVendorAuthorization
{
    Task<VendorAuthorizationSnapshot?> GetAsync(Guid employeeId, CancellationToken cancellationToken);
}

public interface IVendorEmployeeIdentityResolver
{
    Task<Guid?> ResolveAsync(ExternalIdentitySubject subject, CancellationToken cancellationToken);
}

public interface IVendorRepository
{
    Task<IReadOnlyList<VendorSnapshot>> ListAsync(bool includeArchived, CancellationToken cancellationToken);

    Task<VendorSnapshot?> GetAsync(Guid vendorId, CancellationToken cancellationToken);

    Task CreateAsync(
        Vendor vendor,
        IReadOnlyCollection<VendorContact> contacts,
        IReadOnlyCollection<VendorServiceOffering> serviceOfferings,
        IReadOnlyCollection<VendorLink> links,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task UpdateAsync(
        Guid vendorId,
        long expectedRowVersion,
        Vendor vendorValues,
        IReadOnlyCollection<VendorContact> contacts,
        IReadOnlyCollection<VendorServiceOffering> serviceOfferings,
        IReadOnlyCollection<VendorLink> links,
        DateTimeOffset updatedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task ArchiveAsync(
        Guid vendorId,
        long expectedRowVersion,
        Guid archivedByEmployeeId,
        DateTimeOffset archivedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task RestoreAsync(
        Guid vendorId,
        long expectedRowVersion,
        DateTimeOffset restoredAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);
}
