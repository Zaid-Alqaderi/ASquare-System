using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net;

namespace A.Square.PublicApi.IntegrationTests;

internal sealed class SubmissionTestControls
{
    private int _insertSaveArrivals;

    public ManualResetEventSlim? PostBlobStageBarrier { get; set; }

    /// <summary>Set by <see cref="RecordingBlobStorage"/> after staging completes, before waiting on <see cref="PostBlobStageBarrier"/>.</summary>
    public ManualResetEventSlim? BlobStageReached { get; set; }

    public ManualResetEventSlim? InsertSaveBarrier { get; set; }

    /// <summary>Set when enough insert parties have arrived at <see cref="InsertSaveBarrier"/>.</summary>
    public ManualResetEventSlim? InsertReached { get; set; }

    public int InsertSaveBarrierParties { get; set; } = 1;

    public bool ThrowAfterCommit { get; set; }

    public bool ThrowAfterCommitAsCancellation { get; set; }

    public bool FailIdempotencyResolution { get; set; }

    /// <summary>
    /// When true with <see cref="FailIdempotencyResolution"/>, only fail Find calls after a committed insert
    /// (covers ambiguous-outcome resolution). Pre-accept controller/handler lookups still succeed.
    /// </summary>
    public bool FailIdempotencyFindOnlyAfterInsert { get; set; }

    /// <summary>Allow this many FindByIdempotencyKey calls before FailIdempotencyResolution engages.</summary>
    public int IdempotencyFindGraceCount { get; set; }

    private int _idempotencyFindCount;
    private int _committedInsertCount;

    public void NotifyInsertCommitted() => Interlocked.Increment(ref _committedInsertCount);

    public bool ShouldFailIdempotencyFind()
    {
        if (!FailIdempotencyResolution)
        {
            return false;
        }

        if (FailIdempotencyFindOnlyAfterInsert)
        {
            return Volatile.Read(ref _committedInsertCount) > 0;
        }

        var count = Interlocked.Increment(ref _idempotencyFindCount);
        return count > IdempotencyFindGraceCount;
    }

    public TimeSpan? BlobStageDelay { get; set; }

    public TimeSpan? BlobDeleteDelay { get; set; }

    public TimeSpan? MultipartReadDelay { get; set; }

    public HashSet<string> FailDeleteOnceKeys { get; } = new(StringComparer.Ordinal);

    public void Reset()
    {
        PostBlobStageBarrier?.Dispose();
        BlobStageReached?.Dispose();
        InsertSaveBarrier?.Dispose();
        InsertReached?.Dispose();
        PostBlobStageBarrier = null;
        BlobStageReached = null;
        InsertSaveBarrier = null;
        InsertReached = null;
        InsertSaveBarrierParties = 1;
        ThrowAfterCommit = false;
        ThrowAfterCommitAsCancellation = false;
        FailIdempotencyResolution = false;
        FailIdempotencyFindOnlyAfterInsert = false;
        IdempotencyFindGraceCount = 0;
        Interlocked.Exchange(ref _idempotencyFindCount, 0);
        Interlocked.Exchange(ref _committedInsertCount, 0);
        BlobStageDelay = null;
        BlobDeleteDelay = null;
        MultipartReadDelay = null;
        FailDeleteOnceKeys.Clear();
        Interlocked.Exchange(ref _insertSaveArrivals, 0);
    }

    internal void AwaitInsertSaveBarrier(CancellationToken cancellationToken = default)
    {
        var barrier = InsertSaveBarrier;
        if (barrier is null)
        {
            return;
        }

        if (Interlocked.Increment(ref _insertSaveArrivals) >= InsertSaveBarrierParties)
        {
            InsertReached?.Set();
        }

        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
        while (!barrier.IsSet)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DateTime.UtcNow >= deadline)
            {
                break;
            }

            barrier.Wait(TimeSpan.FromMilliseconds(50));
        }

        cancellationToken.ThrowIfCancellationRequested();
    }

    internal bool WaitForBlobStageReached(TimeSpan timeout) =>
        BlobStageReached?.Wait(timeout) == true;

    internal bool WaitForInsertReached(TimeSpan timeout) =>
        InsertReached?.Wait(timeout) == true;
}

internal sealed class SubmissionTrace
{
    private readonly List<string> _events = [];
    private readonly object _gate = new();

    public IReadOnlyList<string> Snapshot
    {
        get
        {
            lock (_gate)
            {
                return [.. _events];
            }
        }
    }

    public void Add(string name)
    {
        lock (_gate)
        {
            _events.Add(name);
        }
    }

    public int IndexOf(string name) => Snapshot.ToList().IndexOf(name);

    public int Count(string name) => Snapshot.Count(item => item == name);

    public IReadOnlyList<string> SpoolDirectories
    {
        get
        {
            lock (_gate)
            {
                return [.. _spoolDirectories];
            }
        }
    }

    private readonly List<string> _spoolDirectories = [];

    public void AddSpoolDirectory(string path)
    {
        lock (_gate)
        {
            _spoolDirectories.Add(path);
        }
    }
}

internal static class SubmissionServiceDecoration
{
    public static void Decorate<TService>(
        IServiceCollection services,
        Func<TService, TService> wrap)
        where TService : class
    {
        var descriptor = services.LastOrDefault(item => item.ServiceType == typeof(TService));
        if (descriptor is null)
        {
            return;
        }

        services.Remove(descriptor);
        services.Add(
            new ServiceDescriptor(
                typeof(TService),
                provider =>
                {
                    TService inner;
                    if (descriptor.ImplementationInstance is TService instance)
                    {
                        inner = instance;
                    }
                    else if (descriptor.ImplementationFactory is not null)
                    {
                        inner = (TService)descriptor.ImplementationFactory(provider)!;
                    }
                    else
                    {
                        inner = (TService)ActivatorUtilities.CreateInstance(
                            provider,
                            descriptor.ImplementationType!);
                    }

                    return wrap(inner);
                },
                descriptor.Lifetime));
    }
}

internal sealed class RequestBodyTraceStartupFilter(SubmissionTrace trace, SubmissionTestControls controls) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use(async (context, rest) =>
            {
                context.Request.Body = new TracingReadStream(context.Request.Body, trace, controls);
                await rest();
            });
            next(app);
        };
    }
}

internal sealed class TracingReadStream(Stream inner, SubmissionTrace trace, SubmissionTestControls controls) : Stream
{
    private bool _logged;
    private bool _delayed;

    public override bool CanRead => inner.CanRead;
    public override bool CanSeek => inner.CanSeek;
    public override bool CanWrite => false;
    public override long Length => inner.Length;
    public override long Position
    {
        get => inner.Position;
        set => inner.Position = value;
    }

    public override void Flush() => inner.Flush();

    public override int Read(byte[] buffer, int offset, int count)
    {
        Log();
        DelaySync();
        return inner.Read(buffer, offset, count);
    }

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        Log();
        await DelayAsync(cancellationToken);
        return await inner.ReadAsync(buffer.AsMemory(offset, count), cancellationToken);
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        Log();
        await DelayAsync(cancellationToken);
        return await inner.ReadAsync(buffer, cancellationToken);
    }

    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

    public override void SetLength(long value) => inner.SetLength(value);

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private void Log()
    {
        if (_logged)
        {
            return;
        }

        _logged = true;
        trace.Add("BodyRead");
    }

    private void DelaySync()
    {
        if (_delayed || controls.MultipartReadDelay is not { } delay)
        {
            return;
        }

        _delayed = true;
        Thread.Sleep(delay);
    }

    private async Task DelayAsync(CancellationToken cancellationToken)
    {
        if (_delayed || controls.MultipartReadDelay is not { } delay)
        {
            return;
        }

        _delayed = true;
        await Task.Delay(delay, cancellationToken);
    }
}

internal sealed class RecordingPermitGate(ISubmissionPermitGate inner, SubmissionTrace trace) : ISubmissionPermitGate
{
    public bool IsConfigured => inner.IsConfigured;

    public async ValueTask<SubmissionPermitResult> AcquireAsync(
        SubmissionRouteKind route,
        string partitionKey,
        CancellationToken cancellationToken)
    {
        trace.Add("Permit");
        return await inner.AcquireAsync(route, partitionKey, cancellationToken);
    }
}

internal sealed class RejectingPermitGate(SubmissionTrace trace) : ISubmissionPermitGate
{
    public bool IsConfigured => true;

    public ValueTask<SubmissionPermitResult> AcquireAsync(
        SubmissionRouteKind route,
        string partitionKey,
        CancellationToken cancellationToken)
    {
        trace.Add("Permit");
        return ValueTask.FromResult(new SubmissionPermitResult { RetryAfterSeconds = 30 });
    }
}

internal sealed class TracingTurnstileVerifier(ITurnstileVerifier inner, SubmissionTrace trace) : ITurnstileVerifier
{
    public async Task VerifyAsync(string token, string expectedAction, CancellationToken cancellationToken)
    {
        trace.Add("Siteverify");
        await inner.VerifyAsync(token, expectedAction, cancellationToken);
    }
}

internal sealed class RecordingOpportunityLookup(
    IApplicableOpportunityLookup inner,
    SubmissionTrace trace) : IApplicableOpportunityLookup
{
    public async Task<ApplicableOpportunity?> FindAsync(string slug, CancellationToken cancellationToken)
    {
        trace.Add("OpportunityRead");
        return await inner.FindAsync(slug, cancellationToken);
    }
}

internal sealed class RecordingDepartmentLookup(
    IPublishedDepartmentServiceLookup inner,
    SubmissionTrace trace) : IPublishedDepartmentServiceLookup
{
    public async Task<PublishedDepartmentSelection?> FindAsync(
        string departmentSlug,
        string? serviceSlug,
        CancellationToken cancellationToken)
    {
        trace.Add("DepartmentRead");
        return await inner.FindAsync(departmentSlug, serviceSlug, cancellationToken);
    }
}

internal sealed class RecordingCareerStore(
    ICareerApplicationAcceptanceStore inner,
    SubmissionTrace trace,
    SubmissionTestControls controls,
    bool failInsert) : ICareerApplicationAcceptanceStore
{
    public async Task<CareerApplicationAcceptanceRecord?> FindByIdempotencyKeyAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken)
    {
        trace.Add("IdempotencyRead");
        if (controls.ShouldFailIdempotencyFind())
        {
            throw new InvalidOperationException("forced idempotency resolution failure");
        }

        return await inner.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
    }

    public async Task<CareerApplicationAcceptanceRecord> InsertAsync(
        CareerApplicationAcceptanceInsertRequest request,
        CancellationToken cancellationToken)
    {
        trace.Add("Insert");
        if (failInsert)
        {
            throw new InvalidOperationException("forced persistence failure");
        }

        var stored = await inner.InsertAsync(request, cancellationToken);
        controls.NotifyInsertCommitted();
        if (controls.ThrowAfterCommitAsCancellation)
        {
            throw new OperationCanceledException("forced post-commit cancellation");
        }

        if (controls.ThrowAfterCommit)
        {
            throw new InvalidOperationException("forced post-commit connection failure");
        }

        return stored;
    }
}

internal sealed class RecordingServiceStore(
    IServiceRequestAcceptanceStore inner,
    SubmissionTrace trace,
    SubmissionTestControls controls,
    bool failInsert) : IServiceRequestAcceptanceStore
{
    public async Task<ServiceRequestAcceptanceRecord?> FindByIdempotencyKeyAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken)
    {
        trace.Add("IdempotencyRead");
        if (controls.ShouldFailIdempotencyFind())
        {
            throw new InvalidOperationException("forced idempotency resolution failure");
        }

        return await inner.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
    }

    public async Task<ServiceRequestAcceptanceRecord> InsertAsync(
        ServiceRequestAcceptanceInsertRequest request,
        CancellationToken cancellationToken)
    {
        trace.Add("Insert");
        if (failInsert)
        {
            throw new InvalidOperationException("forced persistence failure");
        }

        var stored = await inner.InsertAsync(request, cancellationToken);
        controls.NotifyInsertCommitted();
        if (controls.ThrowAfterCommitAsCancellation)
        {
            throw new OperationCanceledException("forced post-commit cancellation");
        }

        if (controls.ThrowAfterCommit)
        {
            throw new InvalidOperationException("forced post-commit connection failure");
        }

        return stored;
    }
}

internal sealed class RecordingBlobStorage(
    IQuarantineBlobStorage inner,
    SubmissionTrace trace,
    SubmissionTestControls controls) : IQuarantineBlobStorage
{
    public bool SupportsEnumeration => inner.SupportsEnumeration;

    public string ProviderIdentity => inner.ProviderIdentity;

    public string GenerateOpaqueStorageKey() => inner.GenerateOpaqueStorageKey();

    public async Task<StagedBlob> StageAsync(
        Stream content,
        string contentType,
        string sha256Hex,
        string kind,
        string correlationId,
        CancellationToken cancellationToken)
    {
        trace.Add("BlobStage");
        if (controls.BlobStageDelay is { } delay)
        {
            await Task.Delay(delay, cancellationToken);
        }

        var staged = await inner.StageAsync(content, contentType, sha256Hex, kind, correlationId, cancellationToken);
        controls.BlobStageReached?.Set();
        controls.PostBlobStageBarrier?.Wait(TimeSpan.FromSeconds(30), cancellationToken);
        return staged;
    }

    public async Task DeleteIdempotentAsync(string storageKey, CancellationToken cancellationToken)
    {
        trace.Add("BlobDelete");
        if (controls.BlobDeleteDelay is { } delay)
        {
            await Task.Delay(delay, cancellationToken);
        }

        if (controls.FailDeleteOnceKeys.Remove(storageKey))
        {
            throw new InvalidOperationException("forced delete failure");
        }

        await inner.DeleteIdempotentAsync(storageKey, cancellationToken);
    }

    public Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken)
        => inner.ExistsAsync(storageKey, cancellationToken);

    public Task<IQuarantineBlobLease> AcquireLeaseAsync(
        string storageKey,
        CancellationToken cancellationToken)
        => inner.AcquireLeaseAsync(storageKey, cancellationToken);

    public async Task DeleteWhileLeasedAsync(
        IQuarantineBlobLease lease,
        CancellationToken cancellationToken)
    {
        if (controls.BlobDeleteDelay is { } delay)
        {
            await Task.Delay(delay, cancellationToken);
        }

        await inner.DeleteWhileLeasedAsync(lease, cancellationToken);
    }

    public Task<QuarantineBlobListPage> ListPageAsync(
        string? continuationToken,
        int pageSize,
        CancellationToken cancellationToken)
        => inner.ListPageAsync(continuationToken, pageSize, cancellationToken);
}

internal sealed class SubmissionLogCapture
{
    public IReadOnlyList<string> Messages
    {
        get
        {
            lock (_gate)
            {
                return _messages.ToArray();
            }
        }
    }

    private readonly List<string> _messages = [];
    private readonly object _gate = new();

    public void Add(string message)
    {
        lock (_gate)
        {
            _messages.Add(message);
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _messages.Clear();
        }
    }
}

internal sealed class SubmissionLogCaptureProvider(SubmissionLogCapture capture) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new CaptureLogger(categoryName, capture);

    public void Dispose()
    {
    }

    private sealed class CaptureLogger(string categoryName, SubmissionLogCapture capture) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            capture.Add($"{logLevel} {categoryName}: {formatter(state, exception)}");
            if (exception is not null)
            {
                capture.Add($"{categoryName}: {exception.GetType().Name}");
            }
        }
    }
}

internal sealed class RecordingTempSpoolFactory(ISubmissionTempSpoolFactory inner, SubmissionTrace trace)
    : ISubmissionTempSpoolFactory
{
    public ISubmissionTempSpool Create(SubmissionRouteKind routeKind)
    {
        var spool = inner.Create(routeKind);
        trace.Add("SpoolCreate");
        trace.AddSpoolDirectory(spool.DirectoryPath);
        return spool;
    }
}

internal sealed class FakeTurnstileHandler : HttpMessageHandler
{
    public string Json { get; set; } = "{}";

    public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

    public bool ThrowTransport { get; set; }

    public TimeSpan? Delay { get; set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (Delay is { } delay)
        {
            await Task.Delay(delay, cancellationToken);
        }

        if (ThrowTransport)
        {
            throw new HttpRequestException("forced transport failure");
        }

        return new HttpResponseMessage(Status)
        {
            Content = new StringContent(Json),
        };
    }
}
