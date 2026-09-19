namespace A.Square.InternalSystem.VendorDirectory.Domain;

public sealed class VendorContact
{
    private VendorContact()
    {
    }

    public VendorContact(
        Guid id,
        Guid vendorId,
        string fullName,
        string? jobTitle,
        string? email,
        string? phoneNumber,
        bool isPrimary,
        DateTimeOffset createdAt)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A contact id is required.", nameof(id));
        }

        if (vendorId == Guid.Empty)
        {
            throw new ArgumentException("A vendor id is required.", nameof(vendorId));
        }

        Id = id;
        VendorId = vendorId;
        FullName = fullName;
        JobTitle = jobTitle;
        Email = email;
        PhoneNumber = phoneNumber;
        IsPrimary = isPrimary;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid VendorId { get; private set; }
    public string FullName { get; set; } = null!;
    public string? JobTitle { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public bool IsPrimary { get; set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? RemovedAt { get; set; }
    public Vendor Vendor { get; private set; } = null!;

    public bool IsActive => RemovedAt is null;

    public void Apply(
        string fullName,
        string? jobTitle,
        string? email,
        string? phoneNumber,
        bool isPrimary,
        DateTimeOffset updatedAt)
    {
        FullName = fullName;
        JobTitle = jobTitle;
        Email = email;
        PhoneNumber = phoneNumber;
        IsPrimary = isPrimary;
        UpdatedAt = updatedAt;
    }

    public void SoftRemove(DateTimeOffset removedAt)
    {
        if (RemovedAt is not null)
        {
            return;
        }

        RemovedAt = removedAt;
        UpdatedAt = removedAt;
        IsPrimary = false;
    }
}
