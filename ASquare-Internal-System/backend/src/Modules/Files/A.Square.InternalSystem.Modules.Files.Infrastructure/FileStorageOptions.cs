namespace A.Square.InternalSystem.Modules.Files.Infrastructure;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    public string? ServiceUri { get; set; }

    public string? AccountName { get; set; }

    public string ContainerName { get; set; } = "internal-files";

    public string AdministrationCommitteeCode { get; set; } = "AdministrationCommittee";

    public bool UseDevelopmentEmulator { get; set; }

    public int TimeoutSeconds { get; set; } = 60;

    public long MaxFileSizeBytes { get; set; } = 100 * 1024 * 1024;

    public int MaxOriginalFileNameLength { get; set; } = 255;

    public int MaxDisplayNameLength { get; set; } = 255;

    public int MaxDescriptionLength { get; set; } = 4_000;

    public string[] AllowedExtensions { get; set; } = [];

    public string[] AllowedContentTypes { get; set; } = [];

    /// <summary>
    /// Test/development-only opt-in for the clean scanner. Production never uses this path.
    /// </summary>
    public bool AllowDevelopmentCleanScan { get; set; }
}
