using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.VendorDirectory.Domain;

public sealed class Vendor : IOptimisticallyConcurrent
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
        string status,
        Guid createdByEmployeeId,
        DateTimeOffset createdAt,
        Guid rowVersion,
        Guid owningDepartmentId)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A vendor id is required.", nameof(id));
        }

        if (createdByEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("A creator employee id is required.", nameof(createdByEmployeeId));
        }

        if (rowVersion == Guid.Empty)
        {
            throw new ArgumentException("A row version is required.", nameof(rowVersion));
        }

        if (owningDepartmentId == Guid.Empty)
        {
            throw new ArgumentException("An owning department id is required.", nameof(owningDepartmentId));
        }

        if (!VendorStatuses.All.Contains(status))
        {
            throw new ArgumentException("Vendor status must be Active or Inactive.", nameof(status));
        }

        Id = id;
        OwningDepartmentId = owningDepartmentId;
        DisplayName = displayName;
        Category = category;
        Description = description;
        Address = address;
        InternalNotes = internalNotes;
        Status = status;
        CreatedByEmployeeId = createdByEmployeeId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        RowVersion = rowVersion;
        Contacts = [];
        ServiceOfferings = [];
        Links = [];
    }

    public Guid Id { get; private set; }
    public Guid OwningDepartmentId { get; private set; }
    public string DisplayName { get; set; } = null!;
    public string Category { get; set; } = null!;
    public string? Description { get; set; }
    public string? Address { get; set; }
    public string? InternalNotes { get; set; }
    public string Status { get; set; } = null!;
    public Guid CreatedByEmployeeId { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
    public Guid? ArchivedByEmployeeId { get; set; }
    public Guid RowVersion { get; set; }
    public List<VendorContact> Contacts { get; private set; } = null!;
    public List<VendorServiceOffering> ServiceOfferings { get; private set; } = null!;
    public List<VendorLink> Links { get; private set; } = null!;

    public bool IsArchived => ArchivedAt is not null;

    public void ApplyHeader(
        string displayName,
        string category,
        string? description,
        string? address,
        string? internalNotes,
        string status,
        DateTimeOffset updatedAt)
    {
        if (IsArchived)
        {
            throw new InvalidOperationException("An archived vendor must be restored before it can be updated.");
        }

        if (!VendorStatuses.All.Contains(status))
        {
            throw new ArgumentException("Vendor status must be Active or Inactive.", nameof(status));
        }

        DisplayName = displayName;
        Category = category;
        Description = description;
        Address = address;
        InternalNotes = internalNotes;
        Status = status;
        UpdatedAt = updatedAt;
    }

    public bool TryArchive(Guid archivedByEmployeeId, DateTimeOffset archivedAt)
    {
        if (IsArchived)
        {
            return false;
        }

        if (archivedByEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("An archiving employee id is required.", nameof(archivedByEmployeeId));
        }

        ArchivedAt = archivedAt;
        ArchivedByEmployeeId = archivedByEmployeeId;
        UpdatedAt = archivedAt;
        return true;
    }

    public bool TryRestore(DateTimeOffset restoredAt)
    {
        if (!IsArchived)
        {
            return false;
        }

        ArchivedAt = null;
        ArchivedByEmployeeId = null;
        UpdatedAt = restoredAt;
        return true;
    }
}
