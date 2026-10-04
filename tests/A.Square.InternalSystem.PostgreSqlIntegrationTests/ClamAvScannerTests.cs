using System.Diagnostics;
using System.Text;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

public sealed class ClamAvScannerTests
{
    private const string EicarText = "X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*";

    private static ClamAvFileScanner CreateScanner(string host, int port, int timeoutSeconds = 5) =>
        new(
            Options.Create(new FileStorageOptions
            {
                Scanner = new FileScannerOptions
                {
                    Provider = FileScannerOptions.ClamAvProvider,
                    Host = host,
                    Port = port,
                    TimeoutSeconds = timeoutSeconds,
                },
            }),
            NullLogger<ClamAvFileScanner>.Instance);

    private static Task<FileScanVerdict> ScanAsync(ClamAvFileScanner scanner, byte[] content)
    {
        var stream = new MemoryStream(content);
        return scanner.ScanAsync(stream, "file.txt", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Clean_content_is_streamed_intact_and_reported_clean()
    {
        await using var server = new FakeClamdServer();
        var scanner = CreateScanner("127.0.0.1", server.Port);

        var result = await ScanAsync(scanner, "hello"u8.ToArray());

        Assert.Equal(FileScanVerdict.Clean, result);
        Assert.Equal("hello", Encoding.UTF8.GetString(Assert.Single(server.ReceivedStreams)));
    }

    [Fact]
    public async Task Content_larger_than_one_chunk_is_framed_and_reassembled_exactly()
    {
        await using var server = new FakeClamdServer();
        var scanner = CreateScanner("127.0.0.1", server.Port);
        var content = new byte[100_000];
        new Random(7).NextBytes(content);

        var result = await ScanAsync(scanner, content);

        Assert.Equal(FileScanVerdict.Clean, result);
        Assert.Equal(content, Assert.Single(server.ReceivedStreams));
    }

    [Fact]
    public async Task Eicar_test_string_is_reported_as_malicious()
    {
        await using var server = new FakeClamdServer();
        var scanner = CreateScanner("127.0.0.1", server.Port);

        Assert.Equal(
            FileScanVerdict.Malicious,
            await ScanAsync(scanner, Encoding.ASCII.GetBytes(EicarText)));
    }

    [Theory]
    [InlineData(FakeClamdServer.Behavior.ReplyError)]
    [InlineData(FakeClamdServer.Behavior.CloseImmediately)]
    public async Task Scanner_errors_and_dropped_connections_fail_closed(FakeClamdServer.Behavior behavior)
    {
        await using var server = new FakeClamdServer(behavior);
        var scanner = CreateScanner("127.0.0.1", server.Port);

        Assert.Equal(FileScanVerdict.Failed, await ScanAsync(scanner, "hello"u8.ToArray()));
    }

    [Fact]
    public async Task Unreachable_scanner_fails_closed()
    {
        var scanner = CreateScanner("127.0.0.1", FakeClamdServer.UnusedPort());

        Assert.Equal(FileScanVerdict.Failed, await ScanAsync(scanner, "hello"u8.ToArray()));
    }

    [Fact]
    public async Task Scanner_that_never_replies_times_out_and_fails_closed()
    {
        await using var server = new FakeClamdServer(FakeClamdServer.Behavior.NeverReply);
        var scanner = CreateScanner("127.0.0.1", server.Port, timeoutSeconds: 1);
        var clock = Stopwatch.StartNew();

        var result = await ScanAsync(scanner, "hello"u8.ToArray());

        Assert.Equal(FileScanVerdict.Failed, result);
        Assert.InRange(clock.Elapsed, TimeSpan.FromMilliseconds(800), TimeSpan.FromSeconds(10));
    }

    [Theory]
    [InlineData("stream: OK\0", FileScanVerdict.Clean)]
    [InlineData("stream: Win.Test.EICAR_HDB-1 FOUND\0", FileScanVerdict.Malicious)]
    [InlineData("INSTREAM size limit exceeded. ERROR\0", FileScanVerdict.Failed)]
    [InlineData("", FileScanVerdict.Failed)]
    [InlineData("OK", FileScanVerdict.Failed)]
    public void Only_an_explicit_ok_reply_is_clean(string reply, FileScanVerdict expected) =>
        Assert.Equal(expected, ClamAvFileScanner.Parse(reply));

    /// <summary>
    /// Runs against a real clamd when CLAMD_HOST (and optionally CLAMD_PORT) is set, for example
    /// <c>docker compose -f docker/infrastructure/clamav/docker-compose.yml up -d</c> then <c>CLAMD_HOST=127.0.0.1</c>.
    /// </summary>
    [Fact]
    public async Task Real_clamd_accepts_clean_content_and_rejects_the_eicar_test_file()
    {
        var host = Environment.GetEnvironmentVariable("CLAMD_HOST");
        if (string.IsNullOrWhiteSpace(host))
        {
            Assert.Skip("CLAMD_HOST is not set; real ClamAV was not exercised.");
        }

        var port = int.TryParse(Environment.GetEnvironmentVariable("CLAMD_PORT"), out var parsed) ? parsed : 3310;
        var scanner = CreateScanner(host, port, timeoutSeconds: 30);

        Assert.Equal(FileScanVerdict.Clean, await ScanAsync(scanner, "hello, not a virus"u8.ToArray()));
        Assert.Equal(
            FileScanVerdict.Malicious,
            await ScanAsync(scanner, Encoding.ASCII.GetBytes(EicarText)));
    }
}
