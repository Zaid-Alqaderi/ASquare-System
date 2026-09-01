namespace A.Square.InternalSystem.Modules.Files.Application;

public sealed class FileUploadPolicy
{
    /// <summary>
    /// Technical resource-safety default. The requirements baseline does not define a business size limit.
    /// </summary>
    public long MaxFileSizeBytes { get; init; } = 100 * 1024 * 1024;

    public int MaxOriginalFileNameLength { get; init; } = 255;

    public int MaxDisplayNameLength { get; init; } = 255;

    public int MaxDescriptionLength { get; init; } = 4_000;

    /// <summary>
    /// Empty means no product allow-list has been approved yet; extension/content-type consistency is still checked.
    /// </summary>
    public IReadOnlySet<string> AllowedExtensions { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Empty means no product allow-list has been approved yet; a supplied media type is still required.
    /// </summary>
    public IReadOnlySet<string> AllowedContentTypes { get; init; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
}
