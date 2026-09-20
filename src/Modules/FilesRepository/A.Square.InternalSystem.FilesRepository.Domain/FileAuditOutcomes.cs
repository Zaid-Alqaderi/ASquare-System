namespace A.Square.InternalSystem.FilesRepository.Domain;

public static class FileAuditOutcomes
{
    public const string Succeeded = "Succeeded";
    public const string Denied = "Denied";
    public const string NotClean = "NotClean";
    public const string NotFound = "NotFound";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        Succeeded,
        Denied,
        NotClean,
        NotFound,
    };
}
