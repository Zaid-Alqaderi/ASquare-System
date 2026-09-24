namespace A.Square.InternalSystem.FileStorage.Domain;

public static class FileScanStatuses
{
    public const string Pending = "Pending";
    public const string Clean = "Clean";
    public const string Malicious = "Malicious";
    public const string Failed = "Failed";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Pending,
        Clean,
        Malicious,
        Failed,
    };
}
