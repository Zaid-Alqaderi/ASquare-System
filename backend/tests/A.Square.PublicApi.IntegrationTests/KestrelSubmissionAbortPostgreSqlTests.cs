using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class KestrelSubmissionAbortPostgreSqlTests
{
    private const string CareerSlug = "wp13-kestrel-abort-career";
    private readonly PostgreSqlFixture _fixture;

    public KestrelSubmissionAbortPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Disconnect_mid_multipart_does_not_accept_or_log_error_cancellation()
    {
        await using var harness = await CreateKestrelHarnessAsync();
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        var address = harness.Factory.KestrelAddress!;

        await SendPartialMultipartAndCloseAsync(address, CareerSlug);
        await Task.Delay(TimeSpan.FromMilliseconds(500));

        await AssertNoAcceptedRowAsync(harness);
        AssertNoErrorCancellationLog(harness);
        await AssertSubsequentCareerAcceptedAsync(harness);
    }

    [Fact]
    public async Task Disconnect_after_staging_before_persist_releases_lease_and_does_not_accept()
    {
        await using var harness = await CreateKestrelHarnessAsync();
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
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
        }

        await AssertNoAcceptedRowAsync(harness);
        AssertNoErrorCancellationLog(harness);
        Assert.All(harness.BlobSpy.StagedKeys, key => Assert.False(harness.BlobSpy.HasActiveLease(key)));
        await AssertSubsequentCareerAcceptedAsync(harness);
    }

    [Fact]
    public async Task Request_timeout_while_body_incomplete_does_not_accept()
    {
        await using var harness = await CreateKestrelHarnessAsync(
            new Dictionary<string, string?>
            {
                ["Submissions:Multipart:MultipartBodyTimeoutSeconds"] = "2",
            });
        await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, CareerSlug);
        var address = harness.Factory.KestrelAddress!;

        await SendIncompleteMultipartAndIdleAsync(address, CareerSlug, TimeSpan.FromSeconds(4));

        await AssertNoAcceptedRowAsync(harness);
        AssertNoErrorCancellationLog(harness);
        await AssertSubsequentCareerAcceptedAsync(harness);
    }

    private Task<SubmissionMigratedHarness> CreateKestrelHarnessAsync(
        IReadOnlyDictionary<string, string?>? extra = null) =>
        SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions
            {
                UseKestrelListener = true,
                ExtraConfiguration = Merge(
                    new Dictionary<string, string?>
                    {
                        ["Submissions:RateLimiting:UploadConcurrency:PermitLimit"] = "1",
                        ["Submissions:RateLimiting:UploadConcurrency:QueueLimit"] = "0",
                        ["Submissions:Reconciliation:QuarantineIntervalSeconds"] = "86400",
                    },
                    extra),
            });

    private static Dictionary<string, string?> Merge(
        Dictionary<string, string?> left,
        IReadOnlyDictionary<string, string?>? right)
    {
        if (right is null)
        {
            return left;
        }

        foreach (var (key, value) in right)
        {
            left[key] = value;
        }

        return left;
    }

    private static async Task SendPartialMultipartAndCloseAsync(Uri address, string slug)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(address.Host, address.Port);
        await using var stream = client.GetStream();
        var boundary = "asq-kestrel-abort";
        var prelude = Encoding.ASCII.GetBytes(
            $"POST /api/v1/career-opportunities/{slug}/applications HTTP/1.1\r\n" +
            $"Host: {address.Authority}\r\n" +
            "Idempotency-Key: 00000000-0000-4000-8000-000000000001\r\n" +
            $"X-ASQ-Turnstile-Token: {SubmissionTestSupport.TurnstileToken}\r\n" +
            $"Content-Type: multipart/form-data; boundary={boundary}\r\n" +
            "Transfer-Encoding: chunked\r\n" +
            "Connection: close\r\n\r\n");
        await stream.WriteAsync(prelude);
        var chunk = Encoding.ASCII.GetBytes(
            $"--{boundary}\r\nContent-Disposition: form-data; name=\"fullName\"\r\n\r\nPartial\r\n");
        var framed = Encoding.ASCII.GetBytes($"{chunk.Length:X}\r\n");
        await stream.WriteAsync(framed);
        await stream.WriteAsync(chunk);
        await stream.WriteAsync("\r\n"u8.ToArray());
        await stream.FlushAsync();
        client.Close();
    }

    private static async Task SendIncompleteMultipartAndIdleAsync(Uri address, string slug, TimeSpan idle)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(address.Host, address.Port);
        await using var stream = client.GetStream();
        var boundary = "asq-kestrel-idle";
        var bodyStart =
            $"--{boundary}\r\nContent-Disposition: form-data; name=\"fullName\"\r\n\r\nZaid Tester\r\n";
        var prelude = Encoding.ASCII.GetBytes(
            $"POST /api/v1/career-opportunities/{slug}/applications HTTP/1.1\r\n" +
            $"Host: {address.Authority}\r\n" +
            "Idempotency-Key: 00000000-0000-4000-8000-000000000002\r\n" +
            $"X-ASQ-Turnstile-Token: {SubmissionTestSupport.TurnstileToken}\r\n" +
            $"Content-Type: multipart/form-data; boundary={boundary}\r\n" +
            "Transfer-Encoding: chunked\r\n" +
            "Connection: keep-alive\r\n\r\n");
        await stream.WriteAsync(prelude);
        var chunk = Encoding.ASCII.GetBytes(bodyStart);
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"{chunk.Length:X}\r\n"));
        await stream.WriteAsync(chunk);
        await stream.WriteAsync("\r\n"u8.ToArray());
        await stream.FlushAsync();
        await Task.Delay(idle);
        client.Close();
    }

    private static async Task AssertNoAcceptedRowAsync(SubmissionMigratedHarness harness)
    {
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        Assert.Equal(0, await db.Set<CareerApplication>().CountAsync(CancellationToken.None));
        Assert.Equal(0, await db.Set<CvFile>().CountAsync(CancellationToken.None));
    }

    private static void AssertNoErrorCancellationLog(SubmissionMigratedHarness harness)
    {
        Assert.DoesNotContain(
            harness.LogCapture.Messages,
            message => message.Contains("Unhandled exception", StringComparison.Ordinal));
        Assert.DoesNotContain(
            harness.LogCapture.Messages,
            message => message.StartsWith("Error ", StringComparison.Ordinal)
                && (message.Contains("OperationCanceled", StringComparison.Ordinal)
                    || message.Contains("TaskCanceled", StringComparison.Ordinal)
                    || message.Contains("canceled", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("cancelled", StringComparison.OrdinalIgnoreCase)));
    }

    private static async Task AssertSubsequentCareerAcceptedAsync(SubmissionMigratedHarness harness)
    {
        HttpResponseMessage? last = null;
        try
        {
            for (var attempt = 0; attempt < 40; attempt++)
            {
                last?.Dispose();
                using var request = SubmissionTestSupport.CreateCareerApplicationMessage(
                    CareerSlug,
                    Guid.NewGuid(),
                    SubmissionTestSupport.BaseCareerScalars());
                last = await harness.Client.SendAsync(request);
                if (last.StatusCode == HttpStatusCode.Created)
                {
                    return;
                }

                if (last.StatusCode != HttpStatusCode.TooManyRequests)
                {
                    break;
                }

                await Task.Delay(50);
            }

            Assert.NotNull(last);
            Assert.Equal(HttpStatusCode.Created, last.StatusCode);
        }
        finally
        {
            last?.Dispose();
        }
    }
}
