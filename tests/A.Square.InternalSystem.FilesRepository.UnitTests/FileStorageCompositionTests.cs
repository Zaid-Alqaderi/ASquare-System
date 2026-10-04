using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.FilesRepository.UnitTests;

public sealed class FileStorageCompositionTests
{
    private static Dictionary<string, string?> ProductionSettings() => new()
    {
        ["FileStorage:ContainerName"] = "internal-files",
        ["FileStorage:Scanner:Provider"] = "ClamAv",
        ["FileStorage:Scanner:Host"] = "clamd",
        ["FileStorage:Scanner:Port"] = "3310",
        ["FileStorage:Scanner:TimeoutSeconds"] = "5",
        ["FileStorage:BackblazeB2:KeyId"] = "test-key-id",
        ["FileStorage:BackblazeB2:ApplicationKey"] = "test-application-key",
        ["FileStorage:BackblazeB2:BucketName"] = "test-bucket",
        ["FileStorage:BackblazeB2:Endpoint"] = "s3.us-west-002.backblazeb2.com",
        ["FileStorage:BackblazeB2:Region"] = "us-west-002",
    };

    private static ServiceProvider Build(
        string environmentName,
        IDictionary<string, string?> settings,
        FileStorageCompositionKind kind = FileStorageCompositionKind.ApplicationHost)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        services.AddFileStorageInfrastructure(configuration, new StubHostEnvironment(environmentName), kind);
        return services.BuildServiceProvider();
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void Every_environment_including_production_uses_backblaze_b2_and_clamav(string environmentName)
    {
        using var provider = Build(environmentName, ProductionSettings());

        Assert.IsType<BackblazeB2ObjectStore>(provider.GetRequiredService<IFileObjectStore>());
        Assert.IsType<ClamAvFileScanner>(provider.GetRequiredService<IFileScanner>());
    }

    [Theory]
    [InlineData(null, null, null, null, null)]
    [InlineData("", "key", "bucket", "s3.us-west-002.backblazeb2.com", "us-west-002")]
    [InlineData("id", "", "bucket", "s3.us-west-002.backblazeb2.com", "us-west-002")]
    [InlineData("id", "key", "", "s3.us-west-002.backblazeb2.com", "us-west-002")]
    [InlineData("id", "key", "bucket", "", "us-west-002")]
    [InlineData("id", "key", "bucket", "s3.us-west-002.backblazeb2.com", "")]
    public void Production_refuses_to_start_without_backblaze_b2_configuration(
        string? keyId,
        string? applicationKey,
        string? bucketName,
        string? endpoint,
        string? region)
    {
        var settings = ProductionSettings();
        settings["FileStorage:BackblazeB2:KeyId"] = keyId;
        settings["FileStorage:BackblazeB2:ApplicationKey"] = applicationKey;
        settings["FileStorage:BackblazeB2:BucketName"] = bucketName;
        settings["FileStorage:BackblazeB2:Endpoint"] = endpoint;
        settings["FileStorage:BackblazeB2:Region"] = region;
        using var services = Build("Production", settings);

        var failure = Assert.Throws<OptionsValidationException>(() =>
            services.GetRequiredService<IOptions<FileStorageOptions>>().Value);
        Assert.Contains("FileStorage:BackblazeB2", failure.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void Development_scanner_is_allowed_only_in_development_and_testing(string environmentName)
    {
        var settings = ProductionSettings();
        settings["FileStorage:Scanner:Provider"] = "Development";
        settings["FileStorage:Scanner:Host"] = null;
        using var provider = Build(environmentName, settings);

        Assert.IsType<DevelopmentFileScanner>(provider.GetRequiredService<IFileScanner>());
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("Development", null)]
    [InlineData("Bogus", "clamd")]
    [InlineData("ClamAv", null)]
    [InlineData("ClamAv", "")]
    public void Production_refuses_to_start_without_a_real_scanner(string? provider, string? host)
    {
        var settings = ProductionSettings();
        settings["FileStorage:Scanner:Provider"] = provider;
        settings["FileStorage:Scanner:Host"] = host;
        using var services = Build("Production", settings);

        var failure = Assert.Throws<OptionsValidationException>(() =>
            services.GetRequiredService<IOptions<FileStorageOptions>>().Value);
        Assert.Contains("FileStorage:Scanner", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Tooling_host_composition_does_not_validate_b2_or_scanner()
    {
        var settings = new Dictionary<string, string?>
        {
            ["FileStorage:BackblazeB2:KeyId"] = "test-key-id",
            ["FileStorage:BackblazeB2:ApplicationKey"] = "test-application-key",
            ["FileStorage:BackblazeB2:BucketName"] = "test-bucket",
            ["FileStorage:BackblazeB2:Endpoint"] = "s3.us-west-002.backblazeb2.com",
            ["FileStorage:BackblazeB2:Region"] = "us-west-002",
        };
        using var provider = Build("Production", settings, FileStorageCompositionKind.ToolingHost);

        Assert.IsType<BackblazeB2ObjectStore>(provider.GetRequiredService<IFileObjectStore>());
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IFileScanner>());
    }

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "FilesRepository.UnitTests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

public sealed class DevelopmentFileScannerTests
{
    private const string EicarText = "X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*";

    [Fact]
    public async Task Eicar_is_malicious_and_ordinary_content_is_clean()
    {
        var scanner = new DevelopmentFileScanner();

        Assert.Equal(
            FileScanVerdict.Malicious,
            await scanner.ScanAsync(new MemoryStream(System.Text.Encoding.ASCII.GetBytes(EicarText)), "eicar.txt", TestContext.Current.CancellationToken));
        Assert.Equal(
            FileScanVerdict.Clean,
            await scanner.ScanAsync(new MemoryStream("hello"u8.ToArray()), "hello.txt", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task The_file_request_overload_scans_the_temporary_file()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, EicarText, TestContext.Current.CancellationToken);
            IFileScanner scanner = new DevelopmentFileScanner();

            var verdict = await scanner.ScanAsync(
                new FileScanRequest("eicar.txt", "text/plain", 68, new string('a', 64), path),
                TestContext.Current.CancellationToken);

            Assert.Equal(FileScanVerdict.Malicious, verdict);
        }
        finally
        {
            File.Delete(path);
        }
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
