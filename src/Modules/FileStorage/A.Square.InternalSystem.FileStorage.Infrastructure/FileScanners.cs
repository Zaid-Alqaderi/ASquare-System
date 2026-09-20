using A.Square.InternalSystem.FileStorage.Application;

namespace A.Square.InternalSystem.FileStorage.Infrastructure;

public sealed class FailClosedFileScanner : IFileScanner
{
    public Task<FileScanVerdict> ScanAsync(FileScanRequest request, CancellationToken cancellationToken) =>
        throw new FileStorageUnavailableException("No production malware-scanning provider is configured.");
}

public sealed class DevelopmentCleanFileScanner(bool enabled) : IFileScanner
{
    public Task<FileScanVerdict> ScanAsync(FileScanRequest request, CancellationToken cancellationToken)
    {
        if (!enabled)
        {
            throw new FileStorageUnavailableException("The development clean-scan opt-in is disabled.");
        }

        return Task.FromResult(FileScanVerdict.Clean);
    }
}
