using A.Square.InternalSystem.VendorDirectory.Domain;

namespace A.Square.InternalSystem.VendorDirectory.Application;

public static class VendorDirectoryAggregateValidation
{
    public static bool TryNormalizeCreateOrUpdate(
        Guid departmentId,
        string? displayName,
        string? category,
        string? description,
        string? address,
        string? internalNotes,
        string? status,
        IReadOnlyList<VendorContactInput> contacts,
        IReadOnlyList<VendorServiceOfferingInput> offerings,
        IReadOnlyList<VendorLinkInput> links,
        bool allowChildIds,
        out VendorCreateDocument? document,
        out string? error)
    {
        document = null;
        error = null;

        if (!VendorDirectoryFieldNormalization.TryNormalizeRequiredFreeText(
                displayName,
                VendorDirectoryFieldNormalization.DisplayNameMaxScalars,
                "displayName",
                out var normalizedDisplayName,
                out error) ||
            !VendorDirectoryFieldNormalization.TryNormalizeRequiredFreeText(
                category,
                VendorDirectoryFieldNormalization.CategoryMaxScalars,
                "category",
                out var normalizedCategory,
                out error) ||
            !VendorDirectoryFieldNormalization.TryNormalizeOptionalFreeText(
                description,
                VendorDirectoryFieldNormalization.DescriptionMaxScalars,
                "description",
                out var normalizedDescription,
                out error) ||
            !VendorDirectoryFieldNormalization.TryNormalizeOptionalFreeText(
                address,
                VendorDirectoryFieldNormalization.AddressMaxScalars,
                "address",
                out var normalizedAddress,
                out error) ||
            !VendorDirectoryFieldNormalization.TryNormalizeOptionalFreeText(
                internalNotes,
                VendorDirectoryFieldNormalization.InternalNotesMaxScalars,
                "internalNotes",
                out var normalizedNotes,
                out error))
        {
            return false;
        }

        var normalizedStatus = string.IsNullOrWhiteSpace(status)
            ? VendorStatuses.Active
            : VendorDirectoryFieldNormalization.TrimCanonicalEdges(status);
        if (!VendorStatuses.All.Contains(normalizedStatus))
        {
            error = "status must be Active or Inactive.";
            return false;
        }

        if (contacts.Count > VendorDirectoryFieldNormalization.MaxActiveContacts ||
            offerings.Count > VendorDirectoryFieldNormalization.MaxActiveServiceOfferings ||
            links.Count > VendorDirectoryFieldNormalization.MaxActiveLinks)
        {
            error = "The vendor child-record limits were exceeded.";
            return false;
        }

        if (contacts.Count(contact => contact.IsPrimary) > 1)
        {
            error = "A vendor may have at most one primary contact.";
            return false;
        }

        var normalizedContacts = new List<VendorContactInput>(contacts.Count);
        var seenContactIds = new HashSet<Guid>();
        foreach (var contact in contacts)
        {
            if (!TryNormalizeContact(contact, allowChildIds, seenContactIds, out var normalizedContact, out error))
            {
                return false;
            }

            normalizedContacts.Add(normalizedContact);
        }

        var normalizedOfferings = new List<VendorServiceOfferingInput>(offerings.Count);
        var seenOfferingIds = new HashSet<Guid>();
        foreach (var offering in offerings)
        {
            if (!TryNormalizeOffering(offering, allowChildIds, seenOfferingIds, out var normalizedOffering, out error))
            {
                return false;
            }

            normalizedOfferings.Add(normalizedOffering);
        }

        var normalizedLinks = new List<VendorLinkInput>(links.Count);
        var seenLinkIds = new HashSet<Guid>();
        foreach (var link in links)
        {
            if (!TryNormalizeLink(link, allowChildIds, seenLinkIds, out var normalizedLink, out error))
            {
                return false;
            }

            normalizedLinks.Add(normalizedLink);
        }

        document = new VendorCreateDocument(
            departmentId,
            normalizedDisplayName,
            normalizedCategory,
            normalizedDescription,
            normalizedAddress,
            normalizedNotes,
            normalizedStatus,
            normalizedContacts,
            normalizedOfferings,
            normalizedLinks);
        return true;
    }

    private static bool TryNormalizeContact(
        VendorContactInput contact,
        bool allowChildIds,
        HashSet<Guid> seenIds,
        out VendorContactInput normalized,
        out string? error)
    {
        normalized = contact;
        error = null;

        Guid? id = contact.Id;
        if (!allowChildIds)
        {
            if (id is not null)
            {
                error = "New vendor contacts must not specify an id.";
                return false;
            }
        }
        else if (id is Guid supplied && supplied != Guid.Empty && !seenIds.Add(supplied))
        {
            error = "A vendor contact cannot be supplied more than once.";
            return false;
        }
        else if (id == Guid.Empty)
        {
            error = "An existing vendor contact id cannot be empty.";
            return false;
        }

        if (!VendorDirectoryFieldNormalization.TryNormalizeRequiredFreeText(
                contact.FullName,
                VendorDirectoryFieldNormalization.ContactNameMaxScalars,
                "fullName",
                out var fullName,
                out error) ||
            !VendorDirectoryFieldNormalization.TryNormalizeOptionalFreeText(
                contact.JobTitle,
                VendorDirectoryFieldNormalization.ContactJobTitleMaxScalars,
                "jobTitle",
                out var jobTitle,
                out error) ||
            !VendorDirectoryFieldNormalization.TryNormalizeOptionalEmail(contact.Email, out var email, out error) ||
            !VendorDirectoryFieldNormalization.TryNormalizeOptionalFreeText(
                contact.PhoneNumber,
                VendorDirectoryFieldNormalization.PhoneNumberMaxScalars,
                "phoneNumber",
                out var phone,
                out error))
        {
            return false;
        }

        normalized = new VendorContactInput(id, fullName, jobTitle, email, phone, contact.IsPrimary);
        return true;
    }

    private static bool TryNormalizeOffering(
        VendorServiceOfferingInput offering,
        bool allowChildIds,
        HashSet<Guid> seenIds,
        out VendorServiceOfferingInput normalized,
        out string? error)
    {
        normalized = offering;
        error = null;

        Guid? id = offering.Id;
        if (!allowChildIds)
        {
            if (id is not null)
            {
                error = "New vendor offerings must not specify an id.";
                return false;
            }
        }
        else if (id is Guid supplied && supplied != Guid.Empty && !seenIds.Add(supplied))
        {
            error = "A vendor service offering cannot be supplied more than once.";
            return false;
        }
        else if (id == Guid.Empty)
        {
            error = "An existing vendor offering id cannot be empty.";
            return false;
        }

        if (!VendorDirectoryFieldNormalization.TryNormalizeRequiredFreeText(
                offering.ServiceName,
                VendorDirectoryFieldNormalization.ServiceNameMaxScalars,
                "serviceName",
                out var serviceName,
                out error) ||
            !VendorDirectoryFieldNormalization.TryNormalizeOptionalFreeText(
                offering.Description,
                VendorDirectoryFieldNormalization.OfferingDescriptionMaxScalars,
                "description",
                out var description,
                out error))
        {
            return false;
        }

        normalized = new VendorServiceOfferingInput(id, serviceName, description);
        return true;
    }

    private static bool TryNormalizeLink(
        VendorLinkInput link,
        bool allowChildIds,
        HashSet<Guid> seenIds,
        out VendorLinkInput normalized,
        out string? error)
    {
        normalized = link;
        error = null;

        Guid? id = link.Id;
        if (!allowChildIds)
        {
            if (id is not null)
            {
                error = "New vendor links must not specify an id.";
                return false;
            }
        }
        else if (id is Guid supplied && supplied != Guid.Empty && !seenIds.Add(supplied))
        {
            error = "A vendor link cannot be supplied more than once.";
            return false;
        }
        else if (id == Guid.Empty)
        {
            error = "An existing vendor link id cannot be empty.";
            return false;
        }

        if (!VendorDirectoryFieldNormalization.TryNormalizeRequiredFreeText(
                link.LinkType,
                VendorDirectoryFieldNormalization.LinkTypeMaxScalars,
                "linkType",
                out var linkType,
                out error) ||
            !VendorDirectoryFieldNormalization.TryCanonicalizeHttpsAbsoluteUri(link.Url, out var url, out error) ||
            url is null)
        {
            return false;
        }

        normalized = new VendorLinkInput(id, linkType, url);
        return true;
    }
}
