namespace A.Square.InternalSystem.FileStorage.Application;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    /// <summary>
    /// Relative or absolute local <c>/storage</c> root used by the single <c>IFileObjectStore</c>
    /// in every environment, including Production (a persistent disk).
    /// </summary>
    public string RootPath { get; set; } = "storage";

    /// <summary>Absolute root resolved at startup from <see cref="RootPath"/>.</summary>
    public string ResolvedRootFullPath { get; set; } = string.Empty;

    /// <summary>Default container (top-level directory under the root) for Files Repository objects.</summary>
    public string ContainerName { get; set; } = "internal-files";

    public FileScannerOptions Scanner { get; set; } = new();
}

/// <summary>Configuration under <c>FileStorage:Scanner</c>.</summary>
public sealed class FileScannerOptions
{
    public const string ClamAvProvider = "ClamAv";

    public const string DevelopmentProvider = "Development";

    /// <summary><c>ClamAv</c> (clamd over TCP) or <c>Development</c> (Development/Testing only).</summary>
    public string? Provider { get; set; }

    public string? Host { get; set; }

    public int Port { get; set; } = 3310;

    public int TimeoutSeconds { get; set; } = 30;
}
