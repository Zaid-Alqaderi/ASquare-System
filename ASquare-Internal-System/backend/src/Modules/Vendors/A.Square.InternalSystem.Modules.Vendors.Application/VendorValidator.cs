using System.Net.Mail;
using A.Square.InternalSystem.Modules.Vendors.Domain;

namespace A.Square.InternalSystem.Modules.Vendors.Application;

public sealed class VendorValidator
{
    private readonly VendorPolicy _policy;

    public VendorValidator(VendorPolicy policy)
    {
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
        if (string.IsNullOrWhiteSpace(_policy.EventsDepartmentCode)
            || string.IsNullOrWhiteSpace(_policy.AdministrationCommitteeCode)
            || _policy.MaxDisplayNameLength <= 0
            || _policy.MaxCategoryLength <= 0
            || _policy.MaxDescriptionLength <= 0
            || _policy.MaxAddressLength <= 0
            || _policy.MaxInternalNotesLength <= 0
            || _policy.MaxContactNameLength <= 0
            || _policy.MaxContactJobTitleLength <= 0
            || _policy.MaxContactEmailLength <= 0
            || _policy.MaxPhoneNumberLength <= 0
            || _policy.MaxServiceNameLength <= 0
            || _policy.MaxLinkTypeLength <= 0
            || _policy.MaxUrlLength <= 0
            || _policy.MaxOfferingDescriptionLength <= 0
            || _policy.MaxContacts <= 0
            || _policy.MaxServiceOfferings <= 0
            || _policy.MaxLinks <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(policy), "Vendor input limits and authorization codes must be configured.");
        }
    }

    public VendorDraft ValidateVendor(
        string displayName,
        string category,
        string? description,
        string? address,
        string? internalNotes,
        VendorStatus status)
    {
        if (status is not (VendorStatus.Active or VendorStatus.Inactive))
        {
            throw new VendorValidationException("Vendor status must be Active or Inactive; Archived is only available through the archive operation.");
        }

        return new VendorDraft(
            Required(displayName, _policy.MaxDisplayNameLength, "vendor display name"),
            Required(category, _policy.MaxCategoryLength, "vendor category"),
            Optional(description, _policy.MaxDescriptionLength, "vendor description"),
            Optional(address, _policy.MaxAddressLength, "vendor address"),
            Optional(internalNotes, _policy.MaxInternalNotesLength, "internal notes"),
            status);
    }

    public VendorContactDraft ValidateContact(VendorContactInput input)
    {
        if (input is null)
        {
            throw new VendorValidationException("A vendor contact is required.");
        }
        return new VendorContactDraft(
            Required(input.FullName, _policy.MaxContactNameLength, "contact full name"),
            Optional(input.JobTitle, _policy.MaxContactJobTitleLength, "contact job title"),
            ValidateEmail(input.Email),
            Optional(input.PhoneNumber, _policy.MaxPhoneNumberLength, "contact phone number"),
            input.IsPrimary);
    }

    public VendorServiceOfferingDraft ValidateServiceOffering(VendorServiceOfferingInput input)
    {
        if (input is null)
        {
            throw new VendorValidationException("A vendor service offering is required.");
        }
        return new VendorServiceOfferingDraft(
            Required(input.ServiceName, _policy.MaxServiceNameLength, "service name"),
            Optional(input.Description, _policy.MaxOfferingDescriptionLength, "service description"));
    }

    public VendorLinkDraft ValidateLink(VendorLinkInput input)
    {
        if (input is null)
        {
            throw new VendorValidationException("A vendor link is required.");
        }
        var linkType = Required(input.LinkType, _policy.MaxLinkTypeLength, "link type");
        var url = Required(input.Url, _policy.MaxUrlLength, "vendor link URL");
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri is null
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(uri.Host)
            || uri.UserInfo.Length > 0)
        {
            throw new VendorValidationException("Vendor links must be valid HTTPS URLs without embedded credentials.");
        }

        return new VendorLinkDraft(linkType, uri.AbsoluteUri);
    }

    public void ValidateCollectionSizes(
        IReadOnlyCollection<VendorContactInput> contacts,
        IReadOnlyCollection<VendorServiceOfferingInput> serviceOfferings,
        IReadOnlyCollection<VendorLinkInput> links)
    {
        ArgumentNullException.ThrowIfNull(contacts);
        ArgumentNullException.ThrowIfNull(serviceOfferings);
        ArgumentNullException.ThrowIfNull(links);
        if (contacts.Count > _policy.MaxContacts
            || serviceOfferings.Count > _policy.MaxServiceOfferings
            || links.Count > _policy.MaxLinks)
        {
            throw new VendorValidationException("The vendor child-record limits were exceeded.");
        }
    }

    public static void ValidateAtMostOnePrimary(IReadOnlyCollection<VendorContactInput> contacts)
    {
        if (contacts.Count(item => item.IsPrimary) > 1)
        {
            throw new VendorValidationException("A vendor may have at most one primary contact.");
        }
    }

    private static string? ValidateEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        var normalized = email.Trim();
        if (!MailAddress.TryCreate(normalized, out var address)
            || address is null
            || !string.Equals(address.Address, normalized, StringComparison.OrdinalIgnoreCase))
        {
            throw new VendorValidationException("The contact email is invalid.");
        }

        return normalized;
    }

    private static string Required(string value, int maxLength, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new VendorValidationException($"The {label} is required.");
        }

        var normalized = value.Trim();
        if (normalized.Length > maxLength || normalized.Any(char.IsControl))
        {
            throw new VendorValidationException($"The {label} is invalid.");
        }

        return normalized;
    }

    private static string? Optional(string? value, int maxLength, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();
        if (normalized.Length > maxLength || normalized.Any(char.IsControl))
        {
            throw new VendorValidationException($"The {label} is invalid.");
        }

        return normalized;
    }
}

public sealed record VendorDraft(
    string DisplayName,
    string Category,
    string? Description,
    string? Address,
    string? InternalNotes,
    VendorStatus Status);

public sealed record VendorContactDraft(
    string FullName,
    string? JobTitle,
    string? Email,
    string? PhoneNumber,
    bool IsPrimary);

public sealed record VendorServiceOfferingDraft(string ServiceName, string? Description);

public sealed record VendorLinkDraft(string LinkType, string Url);
