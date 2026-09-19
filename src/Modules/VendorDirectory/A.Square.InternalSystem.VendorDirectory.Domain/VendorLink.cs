namespace A.Square.InternalSystem.VendorDirectory.Domain;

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
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A link id is required.", nameof(id));
        }

        if (vendorId == Guid.Empty)
        {
            throw new ArgumentException("A vendor id is required.", nameof(vendorId));
        }

        Id = id;
        VendorId = vendorId;
        LinkType = linkType;
        Url = url;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid VendorId { get; private set; }
    public string LinkType { get; set; } = null!;
    public string Url { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? RemovedAt { get; set; }
    public Vendor Vendor { get; private set; } = null!;

    public bool IsActive => RemovedAt is null;

    public void Apply(string linkType, string url)
    {
        LinkType = linkType;
        Url = url;
    }

    public void SoftRemove(DateTimeOffset removedAt)
    {
        RemovedAt ??= removedAt;
    }
}
