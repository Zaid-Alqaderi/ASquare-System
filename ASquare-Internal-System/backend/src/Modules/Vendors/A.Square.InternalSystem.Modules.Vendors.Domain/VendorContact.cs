namespace A.Square.InternalSystem.Modules.Vendors.Domain;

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

    public string FullName { get; private set; } = null!;

    public string? JobTitle { get; private set; }

    public string? Email { get; private set; }

    public string? PhoneNumber { get; private set; }

    public bool IsPrimary { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Vendor Vendor { get; private set; } = null!;

    public void Update(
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
}
