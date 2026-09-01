namespace A.Square.InternalSystem.Modules.Vendors.Domain;

public sealed class VendorLink
{
    private VendorLink()
    {
    }

    public VendorLink(
        Guid id,
        Guid vendorId,
        string linkType,
        string url,
        DateTimeOffset createdAt)
    {
        Id = id;
        VendorId = vendorId;
        LinkType = linkType;
        Url = url;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public Guid VendorId { get; private set; }

    public string LinkType { get; private set; } = null!;

    public string Url { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public Vendor Vendor { get; private set; } = null!;

    public void Update(string linkType, string url)
    {
        LinkType = linkType;
        Url = url;
    }
}
