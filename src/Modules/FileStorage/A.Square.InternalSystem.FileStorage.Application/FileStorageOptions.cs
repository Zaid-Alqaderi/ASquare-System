namespace A.Square.InternalSystem.FileStorage.Application;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    public string? ServiceUri { get; set; }

    public string? AccountName { get; set; }

    public string ContainerName { get; set; } = "internal-files";

    public bool UseLocalFileSystem { get; set; }

    public string? LocalRootPath { get; set; }

    public int TimeoutSeconds { get; set; } = 60;

    public bool AllowDevelopmentCleanScan { get; set; }
}
