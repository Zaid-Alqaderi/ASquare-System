namespace A.Square.InternalSystem.Website.Submissions.Domain;

public static class FileScanStatuses
{
    public const string Pending = "Pending";
    public const string Clean = "Clean";
    public const string Malicious = "Malicious";
    public const string Failed = "Failed";

    public static readonly IReadOnlyList<string> All =
    [
        Pending,
        Clean,
        Malicious,
        Failed,
    ];
}
