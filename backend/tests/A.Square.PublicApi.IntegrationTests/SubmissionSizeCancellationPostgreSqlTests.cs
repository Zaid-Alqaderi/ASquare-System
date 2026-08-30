using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using A.Square.PublicApi.Host;
using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionSizeCancellationPostgreSqlTests
{
    private const string CareerSlug = "wp13-size-cancel-career";
    private readonly PostgreSqlFixture _fixture;

    public SubmissionSizeCancellationPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Application_byte_counter_oversized_cv_maps_to_file_too_large()
    {
        await using var harness = await CreateHarnessAsync();
        var oversized = new byte[SubmissionLimits.MaxCareerCvBytes + 1];
        "%PDF-1.4"u8.CopyTo(oversized);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars(),
            oversized);
        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        await AssertFileTooLargeProblemAsync(response);
        Assert.Equal(0, harness.BlobSpy.StageCount);
    }

    [Fact]
    public async Task Malformed_multipart_with_size_or_length_in_exception_maps_to_validation()
    {
        await using var harness = await CreateHarnessAsync();
        // Oversized part headers force MultipartReader InvalidDataException whose message
        // contains "length", which must not become ASQ-FILE-TOO-LARGE.
        var hugeHeader = new string('H', 20_000);
        var body = $"""
            --asq-test-boundary
            Content-Disposition: form-data; name="fullName"; {hugeHeader}="x"

            Zaid
            --asq-test-boundary--
            """;
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/career-opportunities/{CareerSlug}/applications")
        {
            Content = new StringContent(body.Replace("\r\n", "\n").Replace("\n", "\r\n"), Encoding.UTF8),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("multipart/form-data")
        {
            Parameters = { new NameValueHeaderValue("boundary", "asq-test-boundary") },
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", SubmissionTestSupport.TurnstileToken);

        using var response = await harness.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        Assert.Equal(
            SubmissionErrorCodes.Validation,
            document.RootElement.GetProperty("errorCode").GetString());
        Assert.NotEqual(
            SubmissionErrorCodes.FileTooLarge,
            document.RootElement.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Client_abort_before_body_completion_is_not_logged_as_server_error()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Controls.MultipartReadDelay = TimeSpan.FromSeconds(5);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        try
        {
            using var response = await harness.Client.SendAsync(request, cts.Token);
            _ = response;
        }
        catch (OperationCanceledException)
        {
            // Expected when the client aborts before completion.
        }

        Assert.DoesNotContain(
            harness.LogCapture.Messages,
            message => message.Contains("Unhandled exception", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Cancellation_after_staging_does_not_map_to_generic_500()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Controls.PostBlobStageBarrier = new ManualResetEventSlim(false);
        harness.Controls.BlobStageReached = new ManualResetEventSlim(false);
        using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
            CareerSlug,
            Guid.NewGuid(),
            SubmissionTestSupport.BaseCareerScalars());
        using var cts = new CancellationTokenSource();
        var send = harness.Client.SendAsync(request, cts.Token);
        Assert.True(harness.Controls.WaitForBlobStageReached(TimeSpan.FromSeconds(30)));
        cts.Cancel();
        harness.Controls.PostBlobStageBarrier.Set();
        try
        {
            using var response = await send;
            Assert.NotEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        }
        catch (OperationCanceledException)
        {
            // Client disconnect may surface as cancellation without a response body.
        }

        Assert.DoesNotContain(
            harness.LogCapture.Messages,
            message => message.Contains("Unhandled exception", StringComparison.Ordinal));
    }

    private async Task<SubmissionMigratedHarness> CreateHarnessAsync()
    {
        var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(_fixture.ConnectionString);
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        return harness;
    }

    private static async Task AssertFileTooLargeProblemAsync(HttpResponseMessage response)
    {
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        Assert.Equal(
            PublicApiErrorCodes.FileTooLarge,
            document.RootElement.GetProperty("errorCode").GetString());
    }
}

public sealed class KestrelRequestSizeCancellationTests
{
    [Fact]
    public async Task Oversized_declared_content_length_maps_to_file_too_large()
    {
        await using var host = await KestrelSizeHost.StartAsync(maxRequestBodyBytes: 2048);
        using var client = host.CreateClient();
        using var content = new ByteArrayContent(new byte[4096]);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        using var response = await client.PostAsync(host.Path, content);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        Assert.Equal(PublicApiErrorCodes.FileTooLarge, document.RootElement.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Chunked_body_crossing_envelope_maps_to_file_too_large()
    {
        await using var host = await KestrelSizeHost.StartAsync(maxRequestBodyBytes: 2048);
        using var client = host.CreateClient();
        using var content = new ChunkedOversizedContent(8192);
        using var response = await client.PostAsync(host.Path, content);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        Assert.Equal(PublicApiErrorCodes.FileTooLarge, document.RootElement.GetProperty("errorCode").GetString());
    }

    private sealed class ChunkedOversizedContent(long byteCount) : HttpContent
    {
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            var remaining = byteCount;
            var buffer = new byte[1024];
            while (remaining > 0)
            {
                var chunk = (int)Math.Min(buffer.Length, remaining);
                await stream.WriteAsync(buffer.AsMemory(0, chunk));
                remaining -= chunk;
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}

public sealed class GlobalExceptionHandlerSizeCancellationTests
{
    [Fact]
    public async Task BadHttpRequestException_with_413_maps_to_file_too_large()
    {
        var (handler, httpContext, writer) = CreateHandler();
        var exception = new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge);
        var handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status413PayloadTooLarge, httpContext.Response.StatusCode);
        var body = Encoding.UTF8.GetString(writer.ToArray());
        Assert.Contains(PublicApiErrorCodes.FileTooLarge, body, StringComparison.Ordinal);
        Assert.DoesNotContain("Request body too large", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unrelated_BadHttpRequestException_does_not_map_to_file_too_large()
    {
        var (handler, httpContext, writer) = CreateHandler();
        var exception = new BadHttpRequestException("Malformed request line.", StatusCodes.Status400BadRequest);
        var handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);
        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, httpContext.Response.StatusCode);
        var body = Encoding.UTF8.GetString(writer.ToArray());
        Assert.Contains(PublicApiErrorCodes.Unexpected, body, StringComparison.Ordinal);
        Assert.DoesNotContain(PublicApiErrorCodes.FileTooLarge, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Request_aborted_cancellation_is_not_treated_as_unhandled_500()
    {
        var logger = new CapturingLogger();
        var (handler, httpContext, _) = CreateHandler(logger);
        var aborted = new CancellationTokenSource();
        aborted.Cancel();
        httpContext.RequestAborted = aborted.Token;
        var handled = await handler.TryHandleAsync(
            httpContext,
            new OperationCanceledException(),
            CancellationToken.None);
        Assert.True(handled);
        Assert.NotEqual(StatusCodes.Status500InternalServerError, httpContext.Response.StatusCode);
        Assert.DoesNotContain(logger.Messages, message => message.Contains("Unhandled exception", StringComparison.Ordinal));
    }

    private static (GlobalExceptionHandler Handler, DefaultHttpContext HttpContext, MemoryStream Writer) CreateHandler(
        CapturingLogger? logger = null)
    {
        logger ??= new CapturingLogger();
        var problemDetails = new TestProblemDetailsService();
        var handler = new GlobalExceptionHandler(logger, problemDetails);
        var writer = new MemoryStream();
        var httpContext = new DefaultHttpContext
        {
            Response = { Body = writer },
        };
        httpContext.RequestServices = new ServiceCollection()
            .AddSingleton<IProblemDetailsService>(problemDetails)
            .BuildServiceProvider();
        return (handler, httpContext, writer);
    }

    private sealed class TestProblemDetailsService : IProblemDetailsService
    {
        public ValueTask WriteAsync(ProblemDetailsContext context)
        {
            context.HttpContext.Response.ContentType = "application/problem+json";
            var payload = JsonSerializer.Serialize(context.ProblemDetails);
            var bytes = Encoding.UTF8.GetBytes(payload);
            return new ValueTask(context.HttpContext.Response.Body.WriteAsync(bytes).AsTask());
        }

        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context)
        {
            WriteAsync(context);
            return ValueTask.FromResult(true);
        }
    }

    private sealed class CapturingLogger : ILogger<GlobalExceptionHandler>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }
}

internal sealed class KestrelSizeHost : IAsyncDisposable
{
    private readonly WebApplication _app;

    private KestrelSizeHost(WebApplication app, string path)
    {
        _app = app;
        Path = path;
    }

    public string Path { get; }

    public static async Task<KestrelSizeHost> StartAsync(long maxRequestBodyBytes)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseKestrel();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

        var app = builder.Build();
        app.UseExceptionHandler();
        const string path = "/kestrel-size-probe";
        app.MapPost(path, async (HttpContext context) =>
        {
            var feature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (feature is { IsReadOnly: false })
            {
                feature.MaxRequestBodySize = maxRequestBodyBytes;
            }

            await context.Request.Body.CopyToAsync(Stream.Null);
            return Results.Ok();
        });

        await app.StartAsync();
        return new KestrelSizeHost(app, path);
    }

    public HttpClient CreateClient()
    {
        var address = _app.Urls.First();
        return new HttpClient { BaseAddress = new Uri(address) };
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
