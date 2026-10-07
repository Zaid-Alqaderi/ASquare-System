using System.Text.Json;
using A.Square.InternalSystem.VendorDirectory.Application;
using A.Square.InternalSystem.VendorDirectory.Domain;

namespace A.Square.InternalSystem.VendorDirectory.Api;

internal static class VendorDirectoryBodyJsonParser
{
    public static bool TryParseCreate(JsonElement root, out VendorCreateDocument? document, out string error)
    {
        document = null;
        if (!VendorDirectoryJsonStrictObjectParser.TryValidateObject(
                root,
                VendorDirectoryJsonPropertyAllowlists.CreateBody,
                "create body",
                out var seen,
                out error))
        {
            return false;
        }

        if (!TryParseDepartmentId(root, seen, out var departmentId, out error) ||
            !VendorDirectoryJsonStrictObjectParser.TryParseRequiredString(root, "displayName", seen, out var displayName, out error) ||
            !VendorDirectoryJsonStrictObjectParser.TryParseRequiredString(root, "category", seen, out var category, out error) ||
            !VendorDirectoryJsonStrictObjectParser.TryParseOptionalString(root, "description", seen, out var description, out error) ||
            !VendorDirectoryJsonStrictObjectParser.TryParseOptionalString(root, "address", seen, out var address, out error) ||
            !VendorDirectoryJsonStrictObjectParser.TryParseOptionalString(root, "internalNotes", seen, out var notes, out error) ||
            !TryParseStatus(root, seen, required: false, out var status, out error) ||
            !TryParseContacts(root, seen, allowIds: false, out var contacts, out error) ||
            !TryParseOfferings(root, seen, allowIds: false, out var offerings, out error) ||
            !TryParseLinks(root, seen, allowIds: false, out var links, out error))
        {
            return false;
        }

        if (!VendorDirectoryAggregateValidation.TryNormalizeCreateOrUpdate(
                departmentId,
                displayName,
                category,
                description,
                address,
                notes,
                status,
                contacts,
                offerings,
                links,
                allowChildIds: false,
                out document,
                out var validationError))
        {
            error = validationError ?? "Validation failed.";
            return false;
        }

        return true;
    }

    private static bool TryParseDepartmentId(
        JsonElement root,
        HashSet<string> seen,
        out Guid departmentId,
        out string error)
    {
        departmentId = Guid.Empty;
        error = string.Empty;
        if (!VendorDirectoryJsonStrictObjectParser.TryParseOptionalGuid(root, "departmentId", seen, out var id, out error))
        {
            return false;
        }

        if (id is null)
        {
            error = "departmentId is required.";
            return false;
        }

        if (!VendorDirectoryAuthorization.IsManagedDepartment(id.Value))
        {
            error = "departmentId is not a recognized vendor directory department.";
            return false;
        }

        departmentId = id.Value;
        return true;
    }

    public static bool TryParseUpdate(JsonElement root, out VendorUpdateDocument? document, out string error)
    {
        document = null;
        if (!VendorDirectoryJsonStrictObjectParser.TryValidateObject(
                root,
                VendorDirectoryJsonPropertyAllowlists.UpdateBody,
                "update body",
                out var seen,
                out error))
        {
            return false;
        }

        if (!VendorDirectoryJsonStrictObjectParser.TryParseRowVersion(root, seen, out var rowVersion, out error) ||
            !VendorDirectoryJsonStrictObjectParser.TryParseRequiredString(root, "displayName", seen, out var displayName, out error) ||
            !VendorDirectoryJsonStrictObjectParser.TryParseRequiredString(root, "category", seen, out var category, out error) ||
            !VendorDirectoryJsonStrictObjectParser.TryParseOptionalString(root, "description", seen, out var description, out error) ||
            !VendorDirectoryJsonStrictObjectParser.TryParseOptionalString(root, "address", seen, out var address, out error) ||
            !VendorDirectoryJsonStrictObjectParser.TryParseOptionalString(root, "internalNotes", seen, out var notes, out error) ||
            !TryParseStatus(root, seen, required: true, out var status, out error) ||
            !TryParseContacts(root, seen, allowIds: true, out var contacts, out error) ||
            !TryParseOfferings(root, seen, allowIds: true, out var offerings, out error) ||
            !TryParseLinks(root, seen, allowIds: true, out var links, out error))
        {
            return false;
        }

        if (!VendorDirectoryAggregateValidation.TryNormalizeCreateOrUpdate(
                Guid.Empty,
                displayName,
                category,
                description,
                address,
                notes,
                status,
                contacts,
                offerings,
                links,
                allowChildIds: true,
                out var createDocument,
                out var validationError) ||
            createDocument is null)
        {
            error = validationError ?? "Validation failed.";
            return false;
        }

        document = new VendorUpdateDocument(
            rowVersion,
            createDocument.DisplayName,
            createDocument.Category,
            createDocument.Description,
            createDocument.Address,
            createDocument.InternalNotes,
            createDocument.Status,
            createDocument.Contacts,
            createDocument.ServiceOfferings,
            createDocument.Links);
        return true;
    }

    public static bool TryParseLifecycle(JsonElement root, out Guid rowVersion, out string error)
    {
        rowVersion = Guid.Empty;
        if (!VendorDirectoryJsonStrictObjectParser.TryValidateObject(
                root,
                VendorDirectoryJsonPropertyAllowlists.LifecycleBody,
                "lifecycle body",
                out var seen,
                out error))
        {
            return false;
        }

        return VendorDirectoryJsonStrictObjectParser.TryParseRowVersion(root, seen, out rowVersion, out error);
    }

    private static bool TryParseStatus(
        JsonElement root,
        HashSet<string> seen,
        bool required,
        out string? status,
        out string error)
    {
        status = null;
        error = string.Empty;
        if (!seen.Contains("status"))
        {
            if (required)
            {
                error = "status is required.";
                return false;
            }

            status = VendorStatuses.Active;
            return true;
        }

        var element = root.GetProperty("status");
        if (element.ValueKind != JsonValueKind.String)
        {
            error = "status must be a string.";
            return false;
        }

        status = element.GetString();
        return true;
    }

    private static bool TryParseContacts(
        JsonElement root,
        HashSet<string> seen,
        bool allowIds,
        out List<VendorContactInput> contacts,
        out string error)
    {
        contacts = [];
        error = string.Empty;
        if (!seen.Contains("contacts"))
        {
            return true;
        }

        var element = root.GetProperty("contacts");
        if (element.ValueKind != JsonValueKind.Array)
        {
            error = "contacts must be an array.";
            return false;
        }

        var allowed = allowIds
            ? VendorDirectoryJsonPropertyAllowlists.ContactObject
            : VendorDirectoryJsonPropertyAllowlists.ContactCreateObject;
        foreach (var item in element.EnumerateArray())
        {
            if (!VendorDirectoryJsonStrictObjectParser.TryValidateObject(
                    item,
                    allowed,
                    "contact",
                    out var itemSeen,
                    out error))
            {
                return false;
            }

            if (!VendorDirectoryJsonStrictObjectParser.TryParseOptionalGuid(item, "id", itemSeen, out var id, out error) ||
                (!allowIds && id is not null))
            {
                if (!allowIds && id is not null)
                {
                    error = "New vendor contacts must not specify an id.";
                }

                return false;
            }

            if (!VendorDirectoryJsonStrictObjectParser.TryParseRequiredString(item, "fullName", itemSeen, out var fullName, out error) ||
                !VendorDirectoryJsonStrictObjectParser.TryParseOptionalString(item, "jobTitle", itemSeen, out var jobTitle, out error) ||
                !VendorDirectoryJsonStrictObjectParser.TryParseOptionalString(item, "email", itemSeen, out var email, out error) ||
                !VendorDirectoryJsonStrictObjectParser.TryParseOptionalString(item, "phoneNumber", itemSeen, out var phone, out error) ||
                !VendorDirectoryJsonStrictObjectParser.TryParseOptionalBoolean(item, "isPrimary", itemSeen, false, out var isPrimary, out error))
            {
                return false;
            }

            contacts.Add(new VendorContactInput(id, fullName ?? string.Empty, jobTitle, email, phone, isPrimary));
        }

        return true;
    }

    private static bool TryParseOfferings(
        JsonElement root,
        HashSet<string> seen,
        bool allowIds,
        out List<VendorServiceOfferingInput> offerings,
        out string error)
    {
        offerings = [];
        error = string.Empty;
        if (!seen.Contains("serviceOfferings"))
        {
            return true;
        }

        var element = root.GetProperty("serviceOfferings");
        if (element.ValueKind != JsonValueKind.Array)
        {
            error = "serviceOfferings must be an array.";
            return false;
        }

        var allowed = allowIds
            ? VendorDirectoryJsonPropertyAllowlists.ServiceOfferingObject
            : VendorDirectoryJsonPropertyAllowlists.ServiceOfferingCreateObject;
        foreach (var item in element.EnumerateArray())
        {
            if (!VendorDirectoryJsonStrictObjectParser.TryValidateObject(
                    item,
                    allowed,
                    "serviceOffering",
                    out var itemSeen,
                    out error))
            {
                return false;
            }

            if (!VendorDirectoryJsonStrictObjectParser.TryParseOptionalGuid(item, "id", itemSeen, out var id, out error) ||
                (!allowIds && id is not null))
            {
                if (!allowIds && id is not null)
                {
                    error = "New vendor offerings must not specify an id.";
                }

                return false;
            }

            if (!VendorDirectoryJsonStrictObjectParser.TryParseRequiredString(item, "serviceName", itemSeen, out var serviceName, out error) ||
                !VendorDirectoryJsonStrictObjectParser.TryParseOptionalString(item, "description", itemSeen, out var description, out error))
            {
                return false;
            }

            offerings.Add(new VendorServiceOfferingInput(id, serviceName ?? string.Empty, description));
        }

        return true;
    }

    private static bool TryParseLinks(
        JsonElement root,
        HashSet<string> seen,
        bool allowIds,
        out List<VendorLinkInput> links,
        out string error)
    {
        links = [];
        error = string.Empty;
        if (!seen.Contains("links"))
        {
            return true;
        }

        var element = root.GetProperty("links");
        if (element.ValueKind != JsonValueKind.Array)
        {
            error = "links must be an array.";
            return false;
        }

        var allowed = allowIds
            ? VendorDirectoryJsonPropertyAllowlists.LinkObject
            : VendorDirectoryJsonPropertyAllowlists.LinkCreateObject;
        foreach (var item in element.EnumerateArray())
        {
            if (!VendorDirectoryJsonStrictObjectParser.TryValidateObject(
                    item,
                    allowed,
                    "link",
                    out var itemSeen,
                    out error))
            {
                return false;
            }

            if (!VendorDirectoryJsonStrictObjectParser.TryParseOptionalGuid(item, "id", itemSeen, out var id, out error) ||
                (!allowIds && id is not null))
            {
                if (!allowIds && id is not null)
                {
                    error = "New vendor links must not specify an id.";
                }

                return false;
            }

            if (!VendorDirectoryJsonStrictObjectParser.TryParseRequiredString(item, "linkType", itemSeen, out var linkType, out error) ||
                !VendorDirectoryJsonStrictObjectParser.TryParseRequiredString(item, "url", itemSeen, out var url, out error))
            {
                return false;
            }

            links.Add(new VendorLinkInput(id, linkType ?? string.Empty, url ?? string.Empty));
        }

        return true;
    }
}
