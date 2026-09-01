using A.Square.InternalSystem.Modules.Files.Application;

namespace A.Square.InternalSystem.Modules.Files.Infrastructure;

public sealed class FailClosedFileScanner : IFileScanner
{
    public Task<FileScanVerdict> ScanAsync(FileScanRequest request, CancellationToken cancellationToken) =>
        throw new FileDependencyUnavailableException("No production malware-scanning provider is configured.");
}

public sealed class DevelopmentCleanFileScanner : IFileScanner
{
    private readonly bool _enabled;

    public DevelopmentCleanFileScanner(bool enabled)
    {
        _enabled = enabled;
    }

    public Task<FileScanVerdict> ScanAsync(FileScanRequest request, CancellationToken cancellationToken)
    {
        if (!_enabled)
        {
            throw new FileDependencyUnavailableException("The development clean-scan opt-in is disabled.");
        }

        return Task.FromResult(FileScanVerdict.Clean);
    }
}
