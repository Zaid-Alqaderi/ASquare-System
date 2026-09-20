namespace A.Square.InternalSystem.FilesRepository.Domain;

public static class FileAccessAuditOutcomes
{
    public const string Succeeded = "Succeeded";
    public const string Denied = "Denied";
    public const string NotClean = "NotClean";
    public const string NotFound = "NotFound";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Succeeded,
        Denied,
        NotClean,
        NotFound,
    };
}
