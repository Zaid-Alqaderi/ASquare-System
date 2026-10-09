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

    public static readonly HashSet<string> ExternalLinkCreate = new(StringComparer.Ordinal)
    {
        "displayName",
        "url",
        "description",
        "kind",
        "visibilityChannel",
        "departmentId",
    };

    public static readonly HashSet<string> ExternalLinkUpdate = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "displayName",
        "url",
        "description",
    };
}
