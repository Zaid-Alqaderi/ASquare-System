namespace A.Square.InternalSystem.VendorDirectory.Application;

public static class VendorDirectoryJsonPropertyAllowlists
{
    public static readonly HashSet<string> CreateBody = new(StringComparer.Ordinal)
    {
        "departmentId",
        "displayName",
        "category",
        "description",
        "address",
        "internalNotes",
        "status",
        "contacts",
        "serviceOfferings",
        "links",
    };

    public static readonly HashSet<string> UpdateBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "displayName",
        "category",
        "description",
        "address",
        "internalNotes",
        "status",
        "contacts",
        "serviceOfferings",
        "links",
    };

    public static readonly HashSet<string> LifecycleBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
    };

    public static readonly HashSet<string> ContactObject = new(StringComparer.Ordinal)
    {
        "id",
        "fullName",
        "jobTitle",
        "email",
        "phoneNumber",
        "isPrimary",
    };

    public static readonly HashSet<string> ContactCreateObject = new(StringComparer.Ordinal)
    {
        "fullName",
        "jobTitle",
        "email",
        "phoneNumber",
        "isPrimary",
    };

    public static readonly HashSet<string> ServiceOfferingObject = new(StringComparer.Ordinal)
    {
        "id",
        "serviceName",
        "description",
    };

    public static readonly HashSet<string> ServiceOfferingCreateObject = new(StringComparer.Ordinal)
    {
        "serviceName",
        "description",
    };

    public static readonly HashSet<string> LinkObject = new(StringComparer.Ordinal)
    {
        "id",
        "linkType",
        "url",
    };

    public static readonly HashSet<string> LinkCreateObject = new(StringComparer.Ordinal)
    {
        "linkType",
        "url",
    };
}
