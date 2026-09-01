namespace A.Square.InternalSystem.Modules.Vendors.Application;

public sealed class VendorPolicy
{
    public string EventsDepartmentCode { get; init; } = "Events";

    public string AdministrationCommitteeCode { get; init; } = "AdministrationCommittee";

    public int MaxDisplayNameLength { get; init; } = 255;

    public int MaxCategoryLength { get; init; } = 128;

    public int MaxDescriptionLength { get; init; } = 4000;

    public int MaxAddressLength { get; init; } = 1000;

    public int MaxInternalNotesLength { get; init; } = 4000;

    public int MaxContactNameLength { get; init; } = 255;

    public int MaxContactJobTitleLength { get; init; } = 255;

    public int MaxContactEmailLength { get; init; } = 320;

    public int MaxPhoneNumberLength { get; init; } = 64;

    public int MaxServiceNameLength { get; init; } = 255;

    public int MaxLinkTypeLength { get; init; } = 64;

    public int MaxUrlLength { get; init; } = 2048;

    public int MaxOfferingDescriptionLength { get; init; } = 4000;

    public int MaxContacts { get; init; } = 100;

    public int MaxServiceOfferings { get; init; } = 100;

    public int MaxLinks { get; init; } = 100;
}
