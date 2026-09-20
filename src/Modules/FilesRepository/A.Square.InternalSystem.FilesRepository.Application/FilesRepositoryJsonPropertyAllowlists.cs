namespace A.Square.InternalSystem.FilesRepository.Application;

public static class FilesRepositoryJsonPropertyAllowlists
{
    public static readonly HashSet<string> MetadataUpdate = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "displayName",
        "description",
    };

    public static readonly HashSet<string> Lifecycle = new(StringComparer.Ordinal)
    {
        "rowVersion",
    };
}
