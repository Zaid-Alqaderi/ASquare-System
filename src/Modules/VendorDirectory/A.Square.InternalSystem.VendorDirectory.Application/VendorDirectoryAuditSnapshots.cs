using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.VendorDirectory.Domain;

namespace A.Square.InternalSystem.VendorDirectory.Application;

public static class VendorDirectoryAuditSnapshots
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public static readonly string[] ChangedFieldCodes =
    [
        "display_name",
        "category",
        "status",
        "description",
        "address",
        "internal_notes",
        "contacts",
        "service_offerings",
        "links",
    ];

    public static JsonDocument BuildSafeVendorSnapshot(Vendor vendor, IReadOnlyList<string>? changedFields = null)
    {
        var activeContacts = vendor.Contacts.Count(contact => contact.IsActive);
        var activeOfferings = vendor.ServiceOfferings.Count(offering => offering.IsActive);
        var activeLinks = vendor.Links.Count(link => link.IsActive);
        var payload = new Dictionary<string, object?>
        {
            ["id"] = vendor.Id,
            ["owning_department_id"] = vendor.OwningDepartmentId,
            ["category"] = vendor.Category,
            ["status"] = vendor.Status,
            ["is_archived"] = vendor.IsArchived,
            ["created_by_employee_id"] = vendor.CreatedByEmployeeId,
            ["created_at"] = FormatInstant(vendor.CreatedAt),
            ["updated_at"] = FormatInstant(vendor.UpdatedAt),
            ["archived_by_employee_id"] = vendor.ArchivedByEmployeeId,
            ["archived_at"] = FormatInstant(vendor.ArchivedAt),
            ["contact_count"] = activeContacts,
            ["service_offering_count"] = activeOfferings,
            ["link_count"] = activeLinks,
            ["has_description"] = vendor.Description is not null,
            ["has_address"] = vendor.Address is not null,
            ["has_internal_notes"] = vendor.InternalNotes is not null,
        };

        if (changedFields is not null)
        {
            payload["changed_fields"] = SortChangedFields(changedFields);
        }

        return JsonSerializer.SerializeToDocument(payload, SerializerOptions);
    }

    public static IReadOnlyList<string> SortChangedFields(IEnumerable<string> changedFields) =>
        changedFields
            .Distinct(StringComparer.Ordinal)
            .OrderBy(field => field, StringComparer.Ordinal)
            .ToArray();

    private static string? FormatInstant(DateTimeOffset? value) =>
        value?.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK");
}
