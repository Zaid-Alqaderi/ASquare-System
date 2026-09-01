namespace A.Square.InternalSystem.Modules.Vendors.Domain;

public sealed class Vendor
{
    private Vendor()
    {
    }

    public Vendor(
        Guid id,
        string displayName,
        string category,
        string? description,
        string? address,
        string? internalNotes,
        VendorStatus status,
        Guid createdByEmployeeId,
        DateTimeOffset createdAt)
    {
        Id = id;
        DisplayName = displayName;
        Category = category;
        Description = description;
        Address = address;
        InternalNotes = internalNotes;
        Status = status;
        CreatedByEmployeeId = createdByEmployeeId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        RowVersion = 1;
    }

    public Guid Id { get; private set; }

    public string DisplayName { get; private set; } = null!;

    public string Category { get; private set; } = null!;

    public string? Description { get; private set; }

    public string? Address { get; private set; }

    public string? InternalNotes { get; private set; }

    public VendorStatus Status { get; private set; }

    public Guid CreatedByEmployeeId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public Guid? ArchivedByEmployeeId { get; private set; }

    public long RowVersion { get; private set; }

    public List<VendorContact> Contacts { get; private set; } = [];

    public List<VendorServiceOffering> ServiceOfferings { get; private set; } = [];

    public List<VendorLink> Links { get; private set; } = [];

    public void Update(
        string displayName,
        string category,
        string? description,
        string? address,
        string? internalNotes,
        VendorStatus status,
        DateTimeOffset updatedAt)
    {
        if (Status == VendorStatus.Archived)
        {
            throw new InvalidOperationException("An archived vendor must be restored before it can be updated.");
        }

        if (status == VendorStatus.Archived)
        {
            throw new InvalidOperationException("Archiving must use the archive operation.");
        }

        DisplayName = displayName;
        Category = category;
        Description = description;
        Address = address;
        InternalNotes = internalNotes;
        Status = status;
        UpdatedAt = updatedAt;
        RowVersion++;
    }

    public void Archive(Guid archivedByEmployeeId, DateTimeOffset archivedAt)
    {
        if (Status == VendorStatus.Archived)
        {
            return;
        }

        Status = VendorStatus.Archived;
        ArchivedAt = archivedAt;
        ArchivedByEmployeeId = archivedByEmployeeId;
        UpdatedAt = archivedAt;
        RowVersion++;
    }

    public void Restore(DateTimeOffset restoredAt)
    {
        if (Status != VendorStatus.Archived)
        {
            return;
        }

        Status = VendorStatus.Active;
        ArchivedAt = null;
        ArchivedByEmployeeId = null;
        UpdatedAt = restoredAt;
        RowVersion++;
    }
}
