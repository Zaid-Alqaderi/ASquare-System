using Azure;
using Azure.Core;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Blobs.Specialized;
using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class AzureQuarantineBlobStorage : IQuarantineBlobStorage
{
    public const string ContainerName = "submission-quarantine";
    public const int MinLeaseDurationSeconds = 15;
    public const int MaxLeaseDurationSeconds = 60;

    private static readonly string[] ApprovedBlobHostSuffixes =
    [
        ".blob.core.windows.net",
        ".blob.core.chinacloudapi.cn",
        ".blob.core.usgovcloudapi.net",
    ];

    private readonly BlobContainerClient _container;
    private readonly BlobContainerClient _leaseReleaseContainer;
    private readonly ILogger<AzureQuarantineBlobStorage> _logger;
    private readonly TimeSpan _stageTimeout;
    private readonly TimeSpan _deleteTimeout;
    private readonly TimeSpan _existenceTimeout;
    private readonly TimeSpan _leaseAcquireTimeout;
    private readonly TimeSpan _leaseReleaseTimeout;
    private readonly TimeSpan _leaseDuration;
    private readonly string _providerIdentity;

    public AzureQuarantineBlobStorage(
        BlobContainerClient container,
        IOptions<SubmissionsOptions> options,
        ILogger<AzureQuarantineBlobStorage> logger,
        BlobContainerClient? leaseReleaseContainer = null)
    {
        _container = container;
        _leaseReleaseContainer = leaseReleaseContainer ?? container;
        _logger = logger;
        var blobOptions = options.Value.Blob;
        _stageTimeout = TimeSpan.FromSeconds(
            blobOptions.StageTimeoutSeconds is > 0
                ? blobOptions.StageTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultBlobStageTimeoutSeconds);
        _deleteTimeout = TimeSpan.FromSeconds(
            blobOptions.DeleteTimeoutSeconds is > 0
                ? blobOptions.DeleteTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultBlobDeleteTimeoutSeconds);
        _existenceTimeout = TimeSpan.FromSeconds(
            blobOptions.ExistenceTimeoutSeconds is > 0
                ? blobOptions.ExistenceTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultBlobExistenceTimeoutSeconds);
        _leaseAcquireTimeout = TimeSpan.FromSeconds(
            blobOptions.LeaseAcquireTimeoutSeconds is > 0
                ? blobOptions.LeaseAcquireTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultBlobLeaseAcquireTimeoutSeconds);
        _leaseReleaseTimeout = TimeSpan.FromSeconds(
            blobOptions.LeaseReleaseTimeoutSeconds is > 0
                ? blobOptions.LeaseReleaseTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultBlobLeaseReleaseTimeoutSeconds);
        _leaseDuration = TimeSpan.FromSeconds(
            ResolveLeaseDurationSeconds(blobOptions.LeaseDurationSeconds));
        _providerIdentity = BlobProviderConfiguration.Identity(options.Value);
    }

    public bool SupportsEnumeration => true;

    public string ProviderIdentity => _providerIdentity;

    public string GenerateOpaqueStorageKey() => Guid.NewGuid().ToString("N");

    public async Task<StagedBlob> StageAsync(
        Stream content,
        string contentType,
        string sha256Hex,
        string kind,
        string correlationId,
        CancellationToken cancellationToken)
    {
        var storageKey = GenerateOpaqueStorageKey();
        var blob = _container.GetBlobClient(storageKey);
        using var operationCts = CreateLinkedTimeout(cancellationToken, _stageTimeout);
        try
        {
            var headers = new BlobHttpHeaders { ContentType = contentType };
            var metadata = new Dictionary<string, string>
            {
                ["asqkind"] = SanitizeMetadata(kind),
                ["asqstagedat"] = DateTimeOffset.UtcNow.ToString("O"),
                ["asqcorr"] = SanitizeMetadata(correlationId),
                ["asqsha256"] = SanitizeMetadata(sha256Hex),
            };

            await blob.UploadAsync(
                content,
                new BlobUploadOptions
                {
                    HttpHeaders = headers,
                    Metadata = metadata,
                },
                operationCts.Token);

            return new StagedBlob
            {
                StorageKey = storageKey,
                ContentType = contentType,
                SizeBytes = content.CanSeek ? content.Length : 0,
                Sha256Hex = sha256Hex,
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            _logger.LogError("Quarantine blob staging failed.");
            throw SubmissionException.DependencyUnavailable();
        }
    }

    public async Task DeleteIdempotentAsync(string storageKey, CancellationToken cancellationToken)
    {
        using var operationCts = CreateLinkedTimeout(cancellationToken, _deleteTimeout);
        try
        {
            var blob = _container.GetBlobClient(storageKey);
            await blob.DeleteIfExistsAsync(
                DeleteSnapshotsOption.None,
                cancellationToken: operationCts.Token);
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            _logger.LogError("Quarantine blob compensation delete failed.");
            throw SubmissionException.DependencyUnavailable();
        }
    }

    public async Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken)
    {
        using var operationCts = CreateLinkedTimeout(cancellationToken, _existenceTimeout);
        try
        {
            var blob = _container.GetBlobClient(storageKey);
            var response = await blob.ExistsAsync(cancellationToken: operationCts.Token);
            return response.Value;
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return false;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            _logger.LogError("Quarantine blob existence check failed.");
            throw SubmissionException.DependencyUnavailable();
        }
    }

    public async Task<IQuarantineBlobLease> AcquireLeaseAsync(
        string storageKey,
        CancellationToken cancellationToken)
    {
        using var operationCts = CreateLinkedTimeout(cancellationToken, _leaseAcquireTimeout);
        const int maxAttempts = 3;
        RequestFailedException? lastConflict = null;
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            operationCts.Token.ThrowIfCancellationRequested();
            try
            {
                var blob = _container.GetBlobClient(storageKey);
                var leaseClient = blob.GetBlobLeaseClient();
                await leaseClient.AcquireAsync(_leaseDuration, cancellationToken: operationCts.Token);
                var releaseClient = _leaseReleaseContainer.GetBlobClient(storageKey).GetBlobLeaseClient(leaseClient.LeaseId);
                return new AzureQuarantineBlobLease(
                    leaseClient,
                    releaseClient,
                    storageKey,
                    _leaseDuration,
                    _leaseReleaseTimeout);
            }
            catch (RequestFailedException exception) when (exception.Status is 404 or 409)
            {
                if (exception.Status == 404)
                {
                    throw SubmissionException.DependencyUnavailable();
                }

                lastConflict = exception;
                try
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(50 * (attempt + 1)), operationCts.Token);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                _logger.LogError("Quarantine blob lease acquisition failed.");
                throw SubmissionException.DependencyUnavailable();
            }
        }

        _ = lastConflict;
        throw SubmissionException.DependencyUnavailable();
    }

    public async Task DeleteWhileLeasedAsync(
        IQuarantineBlobLease lease,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lease);
        if (lease is not AzureQuarantineBlobLease azureLease)
        {
            throw SubmissionException.DependencyUnavailable();
        }

        using var operationCts = CreateLinkedTimeout(cancellationToken, _deleteTimeout);
        try
        {
            var blob = _container.GetBlobClient(lease.StorageKey);
            await blob.DeleteIfExistsAsync(
                DeleteSnapshotsOption.None,
                conditions: new BlobRequestConditions { LeaseId = azureLease.LeaseId },
                cancellationToken: operationCts.Token);
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return;
        }
        catch (OperationCanceledException)
        {
            azureLease.AbandonUntilExpiry();
            throw;
        }
        catch (Exception)
        {
            _logger.LogError("Quarantine blob leased delete failed.");
            throw SubmissionException.DependencyUnavailable();
        }
    }

    public async Task<QuarantineBlobListPage> ListPageAsync(
        string? continuationToken,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var effectivePageSize = Math.Clamp(pageSize, 1, 1000);
        try
        {
            var pages = _container
                .GetBlobsAsync(BlobTraits.None, BlobStates.None, prefix: null, cancellationToken)
                .AsPages(
                    string.IsNullOrWhiteSpace(continuationToken) ? null : continuationToken,
                    effectivePageSize);
            await using var enumerator = pages.GetAsyncEnumerator(cancellationToken);
            if (!await enumerator.MoveNextAsync())
            {
                return new QuarantineBlobListPage
                {
                    Entries = [],
                    ContinuationToken = null,
                    EndOfListing = true,
                };
            }

            var page = enumerator.Current;
            var entries = new List<QuarantineBlobCandidate>(page.Values.Count);
            foreach (var blobItem in page.Values)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!blobItem.Properties.LastModified.HasValue)
                {
                    continue;
                }

                entries.Add(
                    new QuarantineBlobCandidate
                    {
                        StorageKey = blobItem.Name,
                        LastModifiedUtc = blobItem.Properties.LastModified.Value,
                    });
            }

            var next = string.IsNullOrEmpty(page.ContinuationToken) ? null : page.ContinuationToken;
            return new QuarantineBlobListPage
            {
                Entries = entries,
                ContinuationToken = next,
                EndOfListing = next is null,
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            _logger.LogError("Quarantine blob listing failed.");
            throw SubmissionException.DependencyUnavailable();
        }
    }

    public async Task VerifyPrivateContainerAsync(CancellationToken cancellationToken)
    {
        var properties = await _container.GetPropertiesAsync(cancellationToken: cancellationToken);
        if (properties.Value.PublicAccess != PublicAccessType.None)
        {
            throw new InvalidOperationException(
                "The submission quarantine container must not allow public blob access.");
        }
    }

    public static BlobContainerClient CreateProductionClient(SubmissionsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.Blob.UseDevelopmentEmulator)
        {
            throw new InvalidOperationException(
                "The development Blob emulator cannot be used in Production.");
        }

        if (!string.Equals(options.Blob.ContainerName, ContainerName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Production Blob storage must use the '{ContainerName}' container.");
        }

        if (!Uri.TryCreate(options.Blob.ServiceUri, UriKind.Absolute, out var serviceUri))
        {
            throw new InvalidOperationException("A production Blob service URI is required.");
        }

        ValidateProductionBlobEndpoint(serviceUri, options.Blob.AccountName);

        var clientOptions = CreateBlobClientOptions(options.Blob);
        var service = new BlobServiceClient(serviceUri, new DefaultAzureCredential(), clientOptions);
        return service.GetBlobContainerClient(ContainerName);
    }

    public static BlobContainerClient CreateProductionReleaseClient(SubmissionsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.Blob.UseDevelopmentEmulator)
        {
            throw new InvalidOperationException(
                "The development Blob emulator cannot be used in Production.");
        }

        if (!string.Equals(options.Blob.ContainerName, ContainerName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Production Blob storage must use the '{ContainerName}' container.");
        }

        if (!Uri.TryCreate(options.Blob.ServiceUri, UriKind.Absolute, out var serviceUri))
        {
            throw new InvalidOperationException("A production Blob service URI is required.");
        }

        ValidateProductionBlobEndpoint(serviceUri, options.Blob.AccountName);
        var service = new BlobServiceClient(
            serviceUri,
            new DefaultAzureCredential(),
            CreateLeaseReleaseClientOptions(options.Blob));
        return service.GetBlobContainerClient(ContainerName);
    }

    public static void ValidateProductionBlobEndpoint(Uri serviceUri, string? expectedAccountName)
    {
        ArgumentNullException.ThrowIfNull(serviceUri);

        if (!serviceUri.IsAbsoluteUri
            || !string.Equals(serviceUri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Production Blob service URIs must use HTTPS.");
        }

        if (!serviceUri.IsDefaultPort)
        {
            throw new InvalidOperationException("Production Blob service URIs must use the default HTTPS port (443).");
        }

        if (!string.IsNullOrEmpty(serviceUri.UserInfo))
        {
            throw new InvalidOperationException("Production Blob service URIs must not include userinfo.");
        }

        if (!string.IsNullOrEmpty(serviceUri.Query) || !string.IsNullOrEmpty(serviceUri.Fragment))
        {
            throw new InvalidOperationException("Production Blob service URIs must not include query or fragment.");
        }

        var path = serviceUri.AbsolutePath;
        if (!string.IsNullOrEmpty(path) && path != "/")
        {
            throw new InvalidOperationException("Production Blob service URIs must not include a path.");
        }

        var host = serviceUri.Host.Trim().ToLowerInvariant();
        if (host.Length == 0 || host.Contains(':', StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Production Blob service URIs must use an approved Azure Blob endpoint.");
        }

        var suffix = ApprovedBlobHostSuffixes.FirstOrDefault(
            approved => host.EndsWith(approved, StringComparison.Ordinal));
        if (suffix is null)
        {
            throw new InvalidOperationException("Production Blob service URIs must use an approved Azure Blob endpoint.");
        }

        var accountFromHost = host[..^suffix.Length];
        if (!IsValidStorageAccountLabel(accountFromHost))
        {
            throw new InvalidOperationException(
                "Production Blob service URIs must use a single valid Azure storage account label.");
        }

        if (string.IsNullOrWhiteSpace(expectedAccountName))
        {
            throw new InvalidOperationException("A production Blob account name is required.");
        }

        var configuredAccount = expectedAccountName.Trim();
        if (!IsValidStorageAccountLabel(configuredAccount)
            || !string.Equals(accountFromHost, configuredAccount, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The configured Blob account name does not match the service URI host.");
        }
    }

    private static bool IsValidStorageAccountLabel(string label) =>
        label.Length is >= 3 and <= 24
        && label.All(ch => ch is (>= 'a' and <= 'z') or (>= '0' and <= '9'));

    public static BlobContainerClient? TryCreateDevelopmentClient(
        SubmissionsOptions options,
        IHostEnvironment environment)
    {
        if (environment.IsProduction())
        {
            return null;
        }

        if (options.Blob.UseDevelopmentEmulator)
        {
            var service = new BlobServiceClient(
                "UseDevelopmentStorage=true",
                CreateBlobClientOptions(options.Blob));
            return service.GetBlobContainerClient(ContainerName);
        }

        if (Uri.TryCreate(options.Blob.ServiceUri, UriKind.Absolute, out var serviceUri))
        {
            var service = new BlobServiceClient(
                serviceUri,
                new DefaultAzureCredential(),
                CreateBlobClientOptions(options.Blob));
            return service.GetBlobContainerClient(ContainerName);
        }

        return null;
    }

    public static BlobContainerClient? TryCreateDevelopmentReleaseClient(
        SubmissionsOptions options,
        IHostEnvironment environment)
    {
        if (environment.IsProduction())
        {
            return null;
        }

        if (options.Blob.UseDevelopmentEmulator)
        {
            var service = new BlobServiceClient(
                "UseDevelopmentStorage=true",
                CreateLeaseReleaseClientOptions(options.Blob));
            return service.GetBlobContainerClient(ContainerName);
        }

        if (Uri.TryCreate(options.Blob.ServiceUri, UriKind.Absolute, out var serviceUri))
        {
            var service = new BlobServiceClient(
                serviceUri,
                new DefaultAzureCredential(),
                CreateLeaseReleaseClientOptions(options.Blob));
            return service.GetBlobContainerClient(ContainerName);
        }

        return null;
    }

    internal static BlobContainerClient CreateClient(
        Uri serviceUri,
        Azure.Storage.StorageSharedKeyCredential credential,
        BlobClientOptions clientOptions) =>
        new BlobServiceClient(serviceUri, credential, clientOptions)
            .GetBlobContainerClient(ContainerName);

    internal static BlobClientOptions CreateBlobClientOptions(BlobOptions blob)
    {
        var options = new BlobClientOptions();
        var timeoutSeconds = blob.TimeoutSeconds is > 0
            ? blob.TimeoutSeconds.Value
            : 60;
        options.Retry.NetworkTimeout = TimeSpan.FromSeconds(timeoutSeconds);
        options.Retry.MaxRetries = 3;
        options.Retry.Mode = RetryMode.Exponential;
        return options;
    }

    internal static BlobClientOptions CreateLeaseReleaseClientOptions(BlobOptions blob)
    {
        var options = new BlobClientOptions();
        var timeoutSeconds = blob.LeaseReleaseTimeoutSeconds is > 0
            ? blob.LeaseReleaseTimeoutSeconds.Value
            : SubmissionsDeadlineCalculator.DefaultBlobLeaseReleaseTimeoutSeconds;
        options.Retry.NetworkTimeout = TimeSpan.FromSeconds(Math.Max(1, timeoutSeconds));
        options.Retry.MaxRetries = 0;
        options.Retry.Mode = RetryMode.Fixed;
        return options;
    }

    internal static int ResolveLeaseDurationSeconds(int? configured)
    {
        if (configured is >= MinLeaseDurationSeconds and <= MaxLeaseDurationSeconds)
        {
            return configured.Value;
        }

        return SubmissionsDeadlineCalculator.DefaultBlobLeaseDurationSeconds;
    }

    private static CancellationTokenSource CreateLinkedTimeout(
        CancellationToken cancellationToken,
        TimeSpan timeout)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (timeout > TimeSpan.Zero)
        {
            source.CancelAfter(timeout);
        }

        return source;
    }

    private static string SanitizeMetadata(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "none";
        }

        var trimmed = new string(value.Where(char.IsLetterOrDigit).Take(64).ToArray());
        return trimmed.Length == 0 ? "none" : trimmed;
    }
}

internal sealed class AzureQuarantineBlobLease : IQuarantineBlobLease
{
    private readonly BlobLeaseClient _leaseClient;
    private readonly BlobLeaseClient _releaseClient;
    private readonly TimeSpan _releaseTimeout;
    private readonly CancellationTokenSource _lifetime = new();
    private int _abandoned;
    private int _released;

    public AzureQuarantineBlobLease(
        BlobLeaseClient leaseClient,
        BlobLeaseClient releaseClient,
        string storageKey,
        TimeSpan duration,
        TimeSpan releaseTimeout)
    {
        _leaseClient = leaseClient;
        _releaseClient = releaseClient;
        _releaseTimeout = releaseTimeout > TimeSpan.Zero
            ? releaseTimeout
            : TimeSpan.FromSeconds(SubmissionsDeadlineCalculator.DefaultBlobLeaseReleaseTimeoutSeconds);
        StorageKey = storageKey;
        if (duration >= TimeSpan.FromSeconds(AzureQuarantineBlobStorage.MinLeaseDurationSeconds))
        {
            _ = RenewLoopAsync(duration);
        }
    }

    public string StorageKey { get; }

    public bool IsAbandonedUntilExpiry => Volatile.Read(ref _abandoned) == 1;

    internal string LeaseId => _leaseClient.LeaseId;

    public void AbandonUntilExpiry()
    {
        Volatile.Write(ref _abandoned, 1);
        try
        {
            _lifetime.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    public async Task ReleaseAsync(CancellationToken cancellationToken)
    {
        if (IsAbandonedUntilExpiry || Interlocked.Exchange(ref _released, 1) == 1)
        {
            return;
        }

        try
        {
            _lifetime.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        await _releaseClient.ReleaseAsync(cancellationToken: cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (!IsAbandonedUntilExpiry && Volatile.Read(ref _released) == 0)
            {
                using var disposeRelease = new CancellationTokenSource(_releaseTimeout);
                try
                {
                    await ReleaseAsync(disposeRelease.Token);
                }
                catch
                {
                    AbandonUntilExpiry();
                }
            }
        }
        catch
        {
        }
        finally
        {
            _lifetime.Dispose();
        }
    }

    private async Task RenewLoopAsync(TimeSpan duration)
    {
        var renewAfter = duration <= TimeSpan.FromSeconds(10)
            ? TimeSpan.FromSeconds(5)
            : duration - TimeSpan.FromSeconds(5);
        try
        {
            while (!_lifetime.IsCancellationRequested && !IsAbandonedUntilExpiry && Volatile.Read(ref _released) == 0)
            {
                await Task.Delay(renewAfter, _lifetime.Token);
                if (IsAbandonedUntilExpiry || Volatile.Read(ref _released) == 1)
                {
                    return;
                }

                await _leaseClient.RenewAsync(cancellationToken: _lifetime.Token);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (RequestFailedException)
        {
        }
    }
}
