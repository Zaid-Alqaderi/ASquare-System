using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.FilesRepository.UnitTests;

public sealed class FileStorageProductionFailClosedTests
{
    [Fact]
    public void Production_ignores_local_filesystem_flag_and_clean_scanner_opt_in()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FileStorage:UseLocalFileSystem"] = "true",
                ["FileStorage:AllowDevelopmentCleanScan"] = "true",
                ["FileStorage:ContainerName"] = "internal-files",
                ["FileStorage:ServiceUri"] = "",
            })
            .Build();
        var environment = new StubHostEnvironment(Environments.Production);

        services.AddFileStorageInfrastructure(configuration, environment);
        using var provider = services.BuildServiceProvider();

        Assert.IsType<UnconfiguredFileObjectStore>(provider.GetRequiredService<IFileObjectStore>());
        Assert.IsType<FailClosedFileScanner>(provider.GetRequiredService<IFileScanner>());
    }

    [Fact]
    public void Testing_environment_uses_local_store_and_honors_clean_scanner_flag()
    {
        var root = Path.Combine(Path.GetTempPath(), "a-square-files-prod-tests", Guid.NewGuid().ToString("N"));
        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FileStorage:UseLocalFileSystem"] = "true",
                ["FileStorage:AllowDevelopmentCleanScan"] = "true",
                ["FileStorage:ContainerName"] = "internal-files",
                ["FileStorage:LocalRootPath"] = root,
            })
            .Build();
        var environment = new StubHostEnvironment("Testing");

        services.AddFileStorageInfrastructure(configuration, environment);
        using var provider = services.BuildServiceProvider();

        Assert.IsType<LocalFileSystemObjectStore>(provider.GetRequiredService<IFileObjectStore>());
        Assert.IsType<DevelopmentCleanFileScanner>(provider.GetRequiredService<IFileScanner>());
    }

    [Fact]
    public void Tooling_host_composition_is_always_fail_closed_without_local_root()
    {
        var probeRoot = Path.Combine(
            Path.GetTempPath(),
            "a-square-files-tooling-probe",
            Guid.NewGuid().ToString("N"));
        Assert.False(Directory.Exists(probeRoot));

        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FileStorage:UseLocalFileSystem"] = "true",
                ["FileStorage:AllowDevelopmentCleanScan"] = "true",
                ["FileStorage:ContainerName"] = "internal-files",
                ["FileStorage:LocalRootPath"] = probeRoot,
            })
            .Build();
        var environment = new StubHostEnvironment(Environments.Development);

        services.AddFileStorageInfrastructure(
            configuration,
            environment,
            FileStorageCompositionKind.ToolingHost);
        using var provider = services.BuildServiceProvider();

        Assert.IsType<UnconfiguredFileObjectStore>(provider.GetRequiredService<IFileObjectStore>());
        Assert.IsType<FailClosedFileScanner>(provider.GetRequiredService<IFileScanner>());
        Assert.False(Directory.Exists(probeRoot));
    }

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "FilesRepository.UnitTests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

[Collection(FilesUploadTempTestCollection.Name)]
public sealed class UploadTemporaryCleanupTests
{
    [Fact]
    public async Task Cancellation_during_validation_removes_temporary_upload_files()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var tempDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "A-Square-InternalSystem",
            "upload-temp");
        Directory.CreateDirectory(tempDirectory);
        var before = Directory.GetFiles(tempDirectory, "*.upload");

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await using var stream = new CancelAfterReadStream(cts, bytesBeforeCancel: 2_048);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            FilesRepositoryContentValidator.ValidateUploadAsync(
                "cancel.pdf",
                "application/pdf",
                declaredSizeBytes: null,
                stream,
                displayName: null,
                description: null,
                cts.Token));

        var after = Directory.GetFiles(tempDirectory, "*.upload");
        Assert.Empty(after.Except(before, StringComparer.Ordinal));
    }

    private sealed class CancelAfterReadStream(CancellationTokenSource cts, int bytesBeforeCancel) : Stream
    {
        private int _remaining = bytesBeforeCancel;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return ReadCore(buffer.AsSpan(offset, count));
        }

        public override int Read(Span<byte> buffer) => ReadCore(buffer);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new ValueTask<int>(ReadCore(buffer.Span));
        }

        private int ReadCore(Span<byte> destination)
        {
            if (_remaining <= 0)
            {
                cts.Cancel();
                cts.Token.ThrowIfCancellationRequested();
            }

            var toWrite = Math.Min(destination.Length, _remaining);
            destination[..toWrite].Fill(0x41);
            _remaining -= toWrite;
            return toWrite;
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

public sealed class MultipartRequestLimitPolicyTests
{
    [Fact]
    public void Multipart_request_limit_allows_exact_file_ceiling_plus_envelope()
    {
        Assert.Equal(104_857_600, FilesRepositoryUploadPolicy.MaxFileSizeBytes);
        Assert.Equal(
            FilesRepositoryUploadPolicy.MaxFileSizeBytes + FilesRepositoryUploadPolicy.MultipartEnvelopeAllowanceBytes,
            FilesRepositoryUploadPolicy.MaxMultipartRequestBodyBytes);
        Assert.True(FilesRepositoryUploadPolicy.MaxMultipartRequestBodyBytes > FilesRepositoryUploadPolicy.MaxFileSizeBytes);
    }
}
