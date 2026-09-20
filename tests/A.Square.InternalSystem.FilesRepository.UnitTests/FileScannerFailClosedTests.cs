using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Infrastructure;

namespace A.Square.InternalSystem.FilesRepository.UnitTests;

public sealed class FileScannerFailClosedTests
{
    [Fact]
    public async Task Development_clean_scanner_fails_closed_when_disabled()
    {
        var scanner = new DevelopmentCleanFileScanner(enabled: false);
        var exception = await Assert.ThrowsAsync<FileStorageUnavailableException>(() =>
            scanner.ScanAsync(
                new FileScanRequest("a.pdf", "application/pdf", 1, new string('a', 64), "temp"),
                TestContext.Current.CancellationToken));
        Assert.Contains("disabled", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Development_clean_scanner_returns_clean_when_enabled()
    {
        var scanner = new DevelopmentCleanFileScanner(enabled: true);
        var verdict = await scanner.ScanAsync(
            new FileScanRequest("a.pdf", "application/pdf", 1, new string('a', 64), "temp"),
            TestContext.Current.CancellationToken);
        Assert.Equal(FileScanVerdict.Clean, verdict);
    }

    [Fact]
    public async Task Fail_closed_scanner_always_throws_unavailable()
    {
        var scanner = new FailClosedFileScanner();
        await Assert.ThrowsAsync<FileStorageUnavailableException>(() =>
            scanner.ScanAsync(
                new FileScanRequest("a.pdf", "application/pdf", 1, new string('a', 64), "temp"),
                TestContext.Current.CancellationToken));
    }
}
