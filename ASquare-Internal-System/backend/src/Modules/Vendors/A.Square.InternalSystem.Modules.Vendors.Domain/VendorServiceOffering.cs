namespace A.Square.InternalSystem.Modules.Vendors.Domain;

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
        Id = id;
        VendorId = vendorId;
        ServiceName = serviceName;
        Description = description;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public Guid VendorId { get; private set; }

    public string ServiceName { get; private set; } = null!;

    public string? Description { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Vendor Vendor { get; private set; } = null!;

    public void Update(string serviceName, string? description)
    {
        ServiceName = serviceName;
        Description = description;
    }
}
