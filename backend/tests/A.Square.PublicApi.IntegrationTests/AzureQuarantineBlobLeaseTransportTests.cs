using System.Net;
using System.Text;
using Azure.Core.Pipeline;
using Azure.Storage;
using Azure.Storage.Blobs;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.IntegrationTests;

public sealed class AzureQuarantineBlobLeaseTransportTests
{
    public const string SentinelLeaseId = "sentinel-lease-id-c0de-4a11-b0b0-leaseidsecret99";

    [Fact]
    public async Task Cancellation_after_processing_before_response_leaves_deletion_applied()
    {
        // Two-gate fake: processing mutates atomically; response delivery may cancel afterward.
        var handler = new FakeAzureBlobHandler
        {
            ProcessDeleteImmediately = true,
            DeleteResponseDelay = Timeout.InfiniteTimeSpan,
        };
        var storage = CreateStorage(handler, networkTimeoutSeconds: 1, deleteTimeoutSeconds: 1, leaseDurationSeconds: 15);
        await using var content = new MemoryStream([1, 2, 3, 4]);
        var staged = await storage.StageAsync(
            content,
            "application/pdf",
            "abc",
            "cv",
            "corr",
            CancellationToken.None);

        await using var lease = await storage.AcquireLeaseAsync(staged.StorageKey, CancellationToken.None);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => storage.DeleteWhileLeasedAsync(lease, CancellationToken.None));
        Assert.True(lease.IsAbandonedUntilExpiry);
        Assert.False(string.IsNullOrWhiteSpace(handler.LastDeleteLeaseId));
        Assert.True(handler.ProcessingCompleted);
        Assert.False(await storage.ExistsAsync(staged.StorageKey, CancellationToken.None));
    }

    [Fact]
    public async Task Cancellation_before_processing_leaves_blob_intact()
    {
        using var block = new ManualResetEventSlim(false);
        var handler = new FakeAzureBlobHandler
        {
            ProcessDeleteImmediately = false,
            BlockProcessing = block,
            DeleteResponseDelay = TimeSpan.Zero,
        };
        var storage = CreateStorage(handler, networkTimeoutSeconds: 1, deleteTimeoutSeconds: 1, leaseDurationSeconds: 15);
        await using var content = new MemoryStream([1, 2, 3, 4]);
        var staged = await storage.StageAsync(
            content,
            "application/pdf",
            "abc",
            "cv",
            "corr",
            CancellationToken.None);

        await using var lease = await storage.AcquireLeaseAsync(staged.StorageKey, CancellationToken.None);
        var deleteTask = storage.DeleteWhileLeasedAsync(lease, CancellationToken.None);
        // Do not release BlockProcessing — the delete timeout must cancel while waiting at gate 1.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => deleteTask);
        Assert.False(handler.ProcessingCompleted);
        Assert.True(await storage.ExistsAsync(staged.StorageKey, CancellationToken.None));
    }

    [Fact]
    public async Task Delete_requires_the_active_lease_id()
    {
        var handler = new FakeAzureBlobHandler();
        var storage = CreateStorage(handler, networkTimeoutSeconds: 5, deleteTimeoutSeconds: 5, leaseDurationSeconds: 15);
        await using var content = new MemoryStream([1, 2, 3, 4]);
        var staged = await storage.StageAsync(
            content,
            "application/pdf",
            "abc",
            "cv",
            "corr",
            CancellationToken.None);
        await using var lease = await storage.AcquireLeaseAsync(staged.StorageKey, CancellationToken.None);

        handler.OverrideDeleteLeaseId = Guid.NewGuid().ToString();
        await Assert.ThrowsAsync<SubmissionException>(
            () => storage.DeleteWhileLeasedAsync(lease, CancellationToken.None));
        Assert.True(await storage.ExistsAsync(staged.StorageKey, CancellationToken.None));

        handler.OverrideDeleteLeaseId = null;
        await storage.DeleteWhileLeasedAsync(lease, CancellationToken.None);
        Assert.False(await storage.ExistsAsync(staged.StorageKey, CancellationToken.None));
        Assert.False(string.IsNullOrWhiteSpace(handler.LastDeleteLeaseId));
    }

    [Fact]
    public async Task Processing_gate_rejects_stale_lease_after_replacement()
    {
        var handler = new FakeAzureBlobHandler();
        var storage = CreateStorage(handler, networkTimeoutSeconds: 5, deleteTimeoutSeconds: 5, leaseDurationSeconds: 15);
        await using var content = new MemoryStream([1, 2, 3, 4]);
        var staged = await storage.StageAsync(
            content,
            "application/pdf",
            "abc",
            "cv",
            "corr",
            CancellationToken.None);

        await using var original = await storage.AcquireLeaseAsync(staged.StorageKey, CancellationToken.None);
        var originalLeaseId = handler.ActiveLeaseId(staged.StorageKey);
        original.AbandonUntilExpiry();
        handler.ExpireLease(staged.StorageKey);
        await using var replacement = await storage.AcquireLeaseAsync(staged.StorageKey, CancellationToken.None);
        Assert.NotEqual(originalLeaseId, handler.ActiveLeaseId(staged.StorageKey));

        // Stale lease ID A against active lease B → 412 at the processing gate; no mutation.
        handler.OverrideDeleteLeaseId = originalLeaseId;
        await Assert.ThrowsAsync<SubmissionException>(
            () => storage.DeleteWhileLeasedAsync(replacement, CancellationToken.None));
        Assert.True(await storage.ExistsAsync(staged.StorageKey, CancellationToken.None));
    }

    [Fact]
    public async Task Expired_lease_with_stale_id_returns_412()
    {
        var handler = new FakeAzureBlobHandler();
        var storage = CreateStorage(handler, networkTimeoutSeconds: 5, deleteTimeoutSeconds: 5, leaseDurationSeconds: 15);
        await using var content = new MemoryStream([1, 2, 3, 4]);
        var staged = await storage.StageAsync(
            content,
            "application/pdf",
            "abc",
            "cv",
            "corr",
            CancellationToken.None);
        await using var lease = await storage.AcquireLeaseAsync(staged.StorageKey, CancellationToken.None);
        var staleId = handler.ActiveLeaseId(staged.StorageKey);
        handler.ExpireLease(staged.StorageKey);
        handler.OverrideDeleteLeaseId = staleId;
        await Assert.ThrowsAsync<SubmissionException>(
            () => storage.DeleteWhileLeasedAsync(lease, CancellationToken.None));
        Assert.True(await storage.ExistsAsync(staged.StorageKey, CancellationToken.None));
    }

    [Fact]
    public async Task Missing_lease_id_on_active_lease_returns_412()
    {
        var handler = new FakeAzureBlobHandler();
        var storage = CreateStorage(handler, networkTimeoutSeconds: 5, deleteTimeoutSeconds: 5, leaseDurationSeconds: 15);
        await using var content = new MemoryStream([1, 2, 3, 4]);
        var staged = await storage.StageAsync(
            content,
            "application/pdf",
            "abc",
            "cv",
            "corr",
            CancellationToken.None);
        await using var lease = await storage.AcquireLeaseAsync(staged.StorageKey, CancellationToken.None);
        handler.OverrideDeleteLeaseId = string.Empty;
        await Assert.ThrowsAsync<SubmissionException>(
            () => storage.DeleteWhileLeasedAsync(lease, CancellationToken.None));
        Assert.True(await storage.ExistsAsync(staged.StorageKey, CancellationToken.None));
    }

    [Fact]
    public async Task Stalled_lease_release_returns_within_cleanup_budget()
    {
        var handler = new FakeAzureBlobHandler { ReleaseDelay = TimeSpan.FromSeconds(30) };
        var storage = CreateStorage(
            handler,
            networkTimeoutSeconds: 60,
            deleteTimeoutSeconds: 5,
            leaseDurationSeconds: 15,
            leaseReleaseTimeoutSeconds: 1);
        await using var content = new MemoryStream([1, 2, 3, 4]);
        var staged = await storage.StageAsync(
            content,
            "application/pdf",
            "abc",
            "cv",
            "corr",
            CancellationToken.None);
        var lease = await storage.AcquireLeaseAsync(staged.StorageKey, CancellationToken.None);
        var started = DateTime.UtcNow;
        await QuarantineBlobLeaseAcquisition.ReleaseQuietlyAsync([lease], TimeSpan.FromSeconds(1));
        var elapsed = DateTime.UtcNow - started;
        Assert.True(elapsed < TimeSpan.FromSeconds(5), $"Azure release ignored cleanup budget ({elapsed}).");
        Assert.True(lease.IsAbandonedUntilExpiry);
        Assert.NotNull(handler.ActiveLeaseId(staged.StorageKey));
    }

    [Fact]
    public async Task Lease_conflict_does_not_log_sentinel_lease_id()
    {
        var handler = new FakeAzureBlobHandler { ForcedLeaseId = SentinelLeaseId };
        var capture = new RecordingLogger();
        var storage = CreateStorage(
            handler,
            networkTimeoutSeconds: 5,
            deleteTimeoutSeconds: 5,
            leaseDurationSeconds: 15,
            logger: capture);
        await using var content = new MemoryStream([1, 2, 3, 4]);
        var staged = await storage.StageAsync(
            content,
            "application/pdf",
            "abc",
            "cv",
            "corr",
            CancellationToken.None);
        await using var held = await storage.AcquireLeaseAsync(staged.StorageKey, CancellationToken.None);
        var exception = await Assert.ThrowsAsync<SubmissionException>(
            () => storage.AcquireLeaseAsync(staged.StorageKey, CancellationToken.None));
        AssertNoLeaseId(exception.ToString());
        AssertNoLeaseId(exception.Message);
        foreach (var entry in capture.Entries)
        {
            AssertNoLeaseId(entry);
        }
    }

    private static void AssertNoLeaseId(string value)
    {
        Assert.DoesNotContain(SentinelLeaseId, value, StringComparison.Ordinal);
        Assert.DoesNotContain("leaseidsecret", value, StringComparison.OrdinalIgnoreCase);
    }

    private static AzureQuarantineBlobStorage CreateStorage(
        FakeAzureBlobHandler handler,
        int networkTimeoutSeconds,
        int deleteTimeoutSeconds,
        int leaseDurationSeconds,
        int leaseReleaseTimeoutSeconds = 1,
        ILogger<AzureQuarantineBlobStorage>? logger = null)
    {
        var options = new SubmissionsOptions
        {
            Blob =
            {
                ServiceUri = "https://devaccount.blob.core.windows.net",
                AccountName = "devaccount",
                ContainerName = AzureQuarantineBlobStorage.ContainerName,
                TimeoutSeconds = networkTimeoutSeconds,
                DeleteTimeoutSeconds = deleteTimeoutSeconds,
                LeaseDurationSeconds = leaseDurationSeconds,
                ExistenceTimeoutSeconds = 5,
                LeaseAcquireTimeoutSeconds = 5,
                StageTimeoutSeconds = 5,
                LeaseReleaseTimeoutSeconds = leaseReleaseTimeoutSeconds,
            },
        };
        var credential = new StorageSharedKeyCredential(
            "devaccount",
            "Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==");
        var operationalOptions = AzureQuarantineBlobStorage.CreateBlobClientOptions(options.Blob);
        operationalOptions.Retry.MaxRetries = 0;
        operationalOptions.Retry.NetworkTimeout = TimeSpan.FromSeconds(networkTimeoutSeconds);
        operationalOptions.Transport = new HttpClientTransport(handler);
        var releaseOptions = AzureQuarantineBlobStorage.CreateLeaseReleaseClientOptions(options.Blob);
        releaseOptions.Transport = new HttpClientTransport(handler);
        var container = AzureQuarantineBlobStorage.CreateClient(
            new Uri("https://devaccount.blob.core.windows.net"),
            credential,
            operationalOptions);
        var releaseContainer = AzureQuarantineBlobStorage.CreateClient(
            new Uri("https://devaccount.blob.core.windows.net"),
            credential,
            releaseOptions);
        return new AzureQuarantineBlobStorage(
            container,
            Options.Create(options),
            logger ?? NullLogger<AzureQuarantineBlobStorage>.Instance,
            releaseContainer);
    }

    private sealed class RecordingLogger : ILogger<AzureQuarantineBlobStorage>
    {
        public List<string> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add(formatter(state, exception));
            Entries.Add(state?.ToString() ?? string.Empty);
            if (state is IEnumerable<KeyValuePair<string, object?>> pairs)
            {
                foreach (var pair in pairs)
                {
                    Entries.Add($"{pair.Key}={pair.Value}");
                }
            }

            if (exception is not null)
            {
                Entries.Add(exception.ToString());
            }
        }
    }

    /// <summary>
    /// Deterministic two-gate Azure Blob fake.
    /// Gate 1 (processing): evaluate lease and perform one atomic mutation.
    /// Gate 2 (response delivery): delay/cancel the HTTP response only — never mutate or re-evaluate.
    /// </summary>
    private sealed class FakeAzureBlobHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, FakeBlob> _blobs = new(StringComparer.Ordinal);
        private readonly object _gate = new();

        public TimeSpan DeleteResponseDelay { get; init; }

        public TimeSpan ReleaseDelay { get; init; }

        /// <summary>When true, processing runs immediately even if BlockProcessing is set.</summary>
        public bool ProcessDeleteImmediately { get; init; } = true;

        /// <summary>When unset, processing waits; cancel before Set → no mutation.</summary>
        public ManualResetEventSlim? BlockProcessing { get; init; }

        public string? ForcedLeaseId { get; init; }

        public string? OverrideDeleteLeaseId { get; set; }

        public string? LastDeleteLeaseId { get; private set; }

        public bool ProcessingCompleted { get; private set; }

        public string? ActiveLeaseId(string blobName)
        {
            lock (_gate)
            {
                return _blobs.TryGetValue(blobName, out var blob) && blob.LeaseExpiresAt > DateTimeOffset.UtcNow
                    ? blob.LeaseId
                    : null;
            }
        }

        public void ExpireLease(string blobName)
        {
            lock (_gate)
            {
                if (_blobs.TryGetValue(blobName, out var blob))
                {
                    // Keep LeaseId so a stale-ID delete against an expired lease returns 412.
                    blob.LeaseExpiresAt = DateTimeOffset.UtcNow.AddSeconds(-1);
                }
            }
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var uri = request.RequestUri ?? throw new InvalidOperationException("Missing URI.");
            var blobName = ExtractBlobName(uri);
            var query = uri.Query;
            if (request.Method == HttpMethod.Get && query.Contains("restype=container", StringComparison.Ordinal)
                && !query.Contains("comp=list", StringComparison.Ordinal))
            {
                return new HttpResponseMessage(HttpStatusCode.OK);
            }

            if (request.Method == HttpMethod.Get && query.Contains("comp=list", StringComparison.Ordinal))
            {
                return ListResponse();
            }

            if (request.Method == HttpMethod.Put && query.Contains("comp=lease", StringComparison.Ordinal))
            {
                return await LeaseAsync(request, blobName, cancellationToken);
            }

            if (request.Method == HttpMethod.Put)
            {
                var bytes = request.Content is null
                    ? []
                    : await request.Content.ReadAsByteArrayAsync(cancellationToken);
                lock (_gate)
                {
                    _blobs[blobName] = new FakeBlob { Content = bytes, LastModified = DateTimeOffset.UtcNow };
                }

                return new HttpResponseMessage(HttpStatusCode.Created);
            }

            if (request.Method == HttpMethod.Head)
            {
                lock (_gate)
                {
                    if (!_blobs.ContainsKey(blobName))
                    {
                        return new HttpResponseMessage(HttpStatusCode.NotFound);
                    }
                }

                return new HttpResponseMessage(HttpStatusCode.OK);
            }

            if (request.Method == HttpMethod.Delete)
            {
                return await DeleteAsync(request, blobName, cancellationToken);
            }

            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        private async Task<HttpResponseMessage> DeleteAsync(
            HttpRequestMessage request,
            string blobName,
            CancellationToken cancellationToken)
        {
            // Gate 1 prep: optional block before processing (cancel → no mutation).
            if (BlockProcessing is not null && !ProcessDeleteImmediately)
            {
                if (!BlockProcessing.Wait(TimeSpan.FromSeconds(30), cancellationToken))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            var presented = OverrideDeleteLeaseId ?? GetHeader(request, "x-ms-lease-id");
            if (presented is not null && presented.Length == 0)
            {
                presented = null;
            }

            LastDeleteLeaseId = presented;
            HttpResponseMessage? earlyFailure = null;

            // Gate 1: one atomic lease evaluation + mutation. Never re-evaluated later.
            lock (_gate)
            {
                if (!_blobs.TryGetValue(blobName, out var blob))
                {
                    earlyFailure = new HttpResponseMessage(HttpStatusCode.NotFound);
                }
                else
                {
                    var leased = blob.LeaseId is not null && blob.LeaseExpiresAt > DateTimeOffset.UtcNow;
                    if (leased)
                    {
                        if (string.IsNullOrEmpty(presented)
                            || !string.Equals(presented, blob.LeaseId, StringComparison.Ordinal))
                        {
                            earlyFailure = new HttpResponseMessage(HttpStatusCode.PreconditionFailed);
                        }
                        else
                        {
                            _blobs.Remove(blobName);
                            ProcessingCompleted = true;
                        }
                    }
                    else if (!string.IsNullOrEmpty(presented)
                        && blob.LeaseId is not null
                        && !string.Equals(presented, blob.LeaseId, StringComparison.Ordinal))
                    {
                        // Wrong/replaced ID against expired or unleased blob → 412.
                        earlyFailure = new HttpResponseMessage(HttpStatusCode.PreconditionFailed);
                    }
                    else if (!string.IsNullOrEmpty(presented)
                        && blob.LeaseId is not null
                        && string.Equals(presented, blob.LeaseId, StringComparison.Ordinal)
                        && blob.LeaseExpiresAt <= DateTimeOffset.UtcNow)
                    {
                        // Expired lease with stale matching ID → 412.
                        earlyFailure = new HttpResponseMessage(HttpStatusCode.PreconditionFailed);
                    }
                    else
                    {
                        // Expired/unleased with no lease condition may delete.
                        _blobs.Remove(blobName);
                        ProcessingCompleted = true;
                    }
                }
            }

            if (earlyFailure is not null)
            {
                return earlyFailure;
            }

            // Gate 2: response delivery only. Delay/cancel here never undoes Gate 1.
            if (DeleteResponseDelay == Timeout.InfiniteTimeSpan)
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            else if (DeleteResponseDelay > TimeSpan.Zero)
            {
                await Task.Delay(DeleteResponseDelay, cancellationToken);
            }

            return new HttpResponseMessage(HttpStatusCode.Accepted);
        }

        private async Task<HttpResponseMessage> LeaseAsync(
            HttpRequestMessage request,
            string blobName,
            CancellationToken cancellationToken)
        {
            var action = GetHeader(request, "x-ms-lease-action");
            if (string.Equals(action, "release", StringComparison.OrdinalIgnoreCase) && ReleaseDelay > TimeSpan.Zero)
            {
                await Task.Delay(ReleaseDelay, cancellationToken);
            }

            lock (_gate)
            {
                if (!_blobs.TryGetValue(blobName, out var blob))
                {
                    return new HttpResponseMessage(HttpStatusCode.NotFound);
                }

                if (string.Equals(action, "acquire", StringComparison.OrdinalIgnoreCase))
                {
                    if (blob.LeaseId is not null && blob.LeaseExpiresAt > DateTimeOffset.UtcNow)
                    {
                        return new HttpResponseMessage(HttpStatusCode.Conflict);
                    }

                    blob.LeaseId = ForcedLeaseId ?? Guid.NewGuid().ToString();
                    blob.LeaseExpiresAt = DateTimeOffset.UtcNow.AddSeconds(15);
                    var response = new HttpResponseMessage(HttpStatusCode.Created);
                    response.Headers.TryAddWithoutValidation("x-ms-lease-id", blob.LeaseId);
                    return response;
                }

                if (string.Equals(action, "release", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(action, "renew", StringComparison.OrdinalIgnoreCase))
                {
                    var leaseId = GetHeader(request, "x-ms-lease-id");
                    if (!string.Equals(leaseId, blob.LeaseId, StringComparison.Ordinal)
                        || blob.LeaseExpiresAt <= DateTimeOffset.UtcNow)
                    {
                        return new HttpResponseMessage(HttpStatusCode.PreconditionFailed);
                    }

                    if (string.Equals(action, "release", StringComparison.OrdinalIgnoreCase))
                    {
                        blob.LeaseId = null;
                    }
                    else
                    {
                        blob.LeaseExpiresAt = DateTimeOffset.UtcNow.AddSeconds(15);
                    }

                    return new HttpResponseMessage(HttpStatusCode.OK);
                }
            }

            return new HttpResponseMessage(HttpStatusCode.BadRequest);
        }

        private HttpResponseMessage ListResponse()
        {
            List<FakeBlob> blobs;
            List<string> names;
            lock (_gate)
            {
                names = [.. _blobs.Keys];
                blobs = [.. _blobs.Values];
            }

            var xml = new StringBuilder();
            xml.Append("""<?xml version="1.0" encoding="utf-8"?><EnumerationResults><Blobs>""");
            for (var i = 0; i < names.Count; i++)
            {
                xml.Append("<Blob><Name>")
                    .Append(names[i])
                    .Append("</Name><Properties><Last-Modified>")
                    .Append(blobs[i].LastModified.ToString("R"))
                    .Append("</Last-Modified></Properties></Blob>");
            }

            xml.Append("</Blobs><NextMarker /></EnumerationResults>");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(xml.ToString(), Encoding.UTF8, "application/xml"),
            };
        }

        private static string ExtractBlobName(Uri uri)
        {
            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            return segments.Length == 0 ? string.Empty : segments[^1];
        }

        private static string? GetHeader(HttpRequestMessage request, string name)
        {
            if (request.Headers.TryGetValues(name, out var values))
            {
                return values.FirstOrDefault();
            }

            return request.Content?.Headers.TryGetValues(name, out values) == true
                ? values.FirstOrDefault()
                : null;
        }

        private sealed class FakeBlob
        {
            public byte[] Content { get; set; } = [];

            public DateTimeOffset LastModified { get; set; }

            public string? LeaseId { get; set; }

            public DateTimeOffset LeaseExpiresAt { get; set; }
        }
    }
}
