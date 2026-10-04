namespace A.Square.InternalSystem.VendorDirectory.Domain;

public static class VendorStatuses
{
    public const string Active = "Active";
    public const string Inactive = "Inactive";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Active,
        Inactive,
    };
}
