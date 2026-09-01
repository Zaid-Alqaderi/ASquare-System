namespace A.Square.InternalSystem.Modules.Vendors.Application;

public interface IVendorService
{
    Task<IReadOnlyList<VendorSnapshot>> ListAsync(
        Guid actorEmployeeId,
        bool includeArchived,
        CancellationToken cancellationToken);

    Task<VendorSnapshot> GetAsync(
        Guid actorEmployeeId,
        Guid vendorId,
        CancellationToken cancellationToken);

    Task<VendorSnapshot> CreateAsync(
        CreateVendorCommand command,
        CancellationToken cancellationToken);

    Task<VendorSnapshot> UpdateAsync(
        UpdateVendorCommand command,
        CancellationToken cancellationToken);

    Task<VendorSnapshot> ArchiveAsync(
        VendorMutationCommand command,
        CancellationToken cancellationToken);

    Task<VendorSnapshot> RestoreAsync(
        VendorMutationCommand command,
        CancellationToken cancellationToken);
}
