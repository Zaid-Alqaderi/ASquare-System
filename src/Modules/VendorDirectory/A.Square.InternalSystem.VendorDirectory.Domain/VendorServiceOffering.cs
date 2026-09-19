namespace A.Square.InternalSystem.VendorDirectory.Domain;

public sealed class VendorServiceOffering
{
    private VendorServiceOffering()
    {
    }

    public VendorServiceOffering(
        Guid id,
        Guid vendorId,
        string serviceName,
        string? description,
        DateTimeOffset createdAt)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A service offering id is required.", nameof(id));
        }

        if (vendorId == Guid.Empty)
        {
            throw new ArgumentException("A vendor id is required.", nameof(vendorId));
        }

        Id = id;
        VendorId = vendorId;
        ServiceName = serviceName;
        Description = description;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid VendorId { get; private set; }
    public string ServiceName { get; set; } = null!;
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? RemovedAt { get; set; }
    public Vendor Vendor { get; private set; } = null!;

    public bool IsActive => RemovedAt is null;

    public void Apply(string serviceName, string? description)
    {
        ServiceName = serviceName;
        Description = description;
    }

    public void SoftRemove(DateTimeOffset removedAt)
    {
        RemovedAt ??= removedAt;
    }
}
