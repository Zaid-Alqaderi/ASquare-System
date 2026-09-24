namespace A.Square.InternalSystem.FileStorage.Application;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    /// <summary>
    /// Relative or absolute root for the path-based <c>IFileStorage</c> adapter (Chat, Submissions).
    /// </summary>
    public string RootPath { get; set; } = "storage";

    /// <summary>Absolute root resolved at startup from <see cref="RootPath"/>.</summary>
    public string ResolvedRootFullPath { get; set; } = string.Empty;

    public string? ServiceUri { get; set; }

    public string? AccountName { get; set; }

    public string ContainerName { get; set; } = "internal-files";

    public bool UseLocalFileSystem { get; set; }

    public string? LocalRootPath { get; set; }

    public int TimeoutSeconds { get; set; } = 60;

    public bool AllowDevelopmentCleanScan { get; set; }
}
