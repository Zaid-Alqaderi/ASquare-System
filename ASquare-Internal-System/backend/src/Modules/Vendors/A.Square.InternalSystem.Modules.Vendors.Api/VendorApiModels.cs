using A.Square.InternalSystem.Modules.Vendors.Domain;

namespace A.Square.InternalSystem.Modules.Vendors.Api;

public sealed class VendorContactRequest
{
    public Guid? Id { get; set; }

    public string? FullName { get; set; }

    public string? JobTitle { get; set; }

    public string? Email { get; set; }

    public string? PhoneNumber { get; set; }

    public bool IsPrimary { get; set; }
}

public sealed class VendorServiceOfferingRequest
{
    public Guid? Id { get; set; }

    public string? ServiceName { get; set; }

    public string? Description { get; set; }
}

public sealed class VendorLinkRequest
{
    public Guid? Id { get; set; }

    public string? LinkType { get; set; }

    public string? Url { get; set; }
}

public sealed class CreateVendorRequest
{
    public string? DisplayName { get; set; }

    public string? Category { get; set; }

    public string? Description { get; set; }

    public string? Address { get; set; }

    public string? InternalNotes { get; set; }

    public VendorStatus Status { get; set; } = VendorStatus.Active;

    public VendorContactRequest[] Contacts { get; set; } = [];

    public VendorServiceOfferingRequest[] ServiceOfferings { get; set; } = [];

    public VendorLinkRequest[] Links { get; set; } = [];
}

public sealed class UpdateVendorRequest
{
    public long RowVersion { get; set; }

    public string? DisplayName { get; set; }

    public string? Category { get; set; }

    public string? Description { get; set; }

    public string? Address { get; set; }

    public string? InternalNotes { get; set; }

    public VendorStatus Status { get; set; } = VendorStatus.Active;

    public VendorContactRequest[] Contacts { get; set; } = [];

    public VendorServiceOfferingRequest[] ServiceOfferings { get; set; } = [];

    public VendorLinkRequest[] Links { get; set; } = [];
}

public sealed class VendorMutationRequest
{
    public long RowVersion { get; set; }
}
