using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using A.Square.InternalSystem.FileStorage.Application;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.FileStorage.Infrastructure;

/// <summary>
/// ClamAV clamd client using the <c>INSTREAM</c> command over TCP. Fails closed: anything other than an
/// explicit <c>OK</c> reply is not <see cref="FileScanVerdict.Clean"/>.
/// </summary>
public sealed class ClamAvFileScanner(
    IOptions<FileStorageOptions> options,
    ILogger<ClamAvFileScanner> logger) : IFileScanner
{
    private const int ChunkSize = 16 * 1024;
    private const int MaxReplyBytes = 1024;

    public async Task<FileScanVerdict> ScanAsync(
        Stream content,
        string originalFileName,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        _ = originalFileName;
        var settings = options.Value.Scanner;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, settings.TimeoutSeconds)));
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(settings.Host!, settings.Port, deadline.Token);
            await using var network = client.GetStream();
            await network.WriteAsync("zINSTREAM\0"u8.ToArray(), deadline.Token);

            var buffer = new byte[ChunkSize];
            var prefix = new byte[4];
            int read;
            while ((read = await content.ReadAsync(buffer, deadline.Token)) > 0)
            {
                BinaryPrimitives.WriteInt32BigEndian(prefix, read);
                await network.WriteAsync(prefix, deadline.Token);
                await network.WriteAsync(buffer.AsMemory(0, read), deadline.Token);
            }

            await network.WriteAsync(new byte[4], deadline.Token);
            await network.FlushAsync(deadline.Token);
            return Parse(await ReadReplyAsync(network, deadline.Token));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // Includes the timeout (our own linked token), refused connections and protocol errors.
            logger.LogWarning("File scan failed closed with {FailureType}.", exception.GetType().Name);
            return FileScanVerdict.Failed;
        }
    }

    internal static FileScanVerdict Parse(string reply)
    {
        var trimmed = reply.Trim('\0', '\n', '\r', ' ');
        if (trimmed.EndsWith(" FOUND", StringComparison.Ordinal))
        {
            return FileScanVerdict.Malicious;
        }

        return trimmed.EndsWith(": OK", StringComparison.Ordinal)
            ? FileScanVerdict.Clean
            : FileScanVerdict.Failed;
    }

    private static async Task<string> ReadReplyAsync(NetworkStream network, CancellationToken cancellationToken)
    {
        var reply = new byte[MaxReplyBytes];
        var length = 0;
        while (length < reply.Length)
        {
            var read = await network.ReadAsync(reply.AsMemory(length), cancellationToken);
            if (read == 0)
            {
                break;
            }

            length += read;
            if (Array.IndexOf(reply, (byte)0, 0, length) >= 0)
            {
                break;
            }
        }

        return Encoding.UTF8.GetString(reply, 0, length);
    }
}

/// <summary>
/// Development/Testing-only scanner: reports the standard EICAR test string as
/// <see cref="FileScanVerdict.Malicious"/> and everything else as clean. Never registered outside
/// Development/Testing.
/// </summary>
public sealed class DevelopmentFileScanner : IFileScanner
{
    private static readonly byte[] Eicar =
        "X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*"u8.ToArray();

    private const int MaxInspectedBytes = 1024 * 1024;

    public async Task<FileScanVerdict> ScanAsync(
        Stream content,
        string originalFileName,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        _ = originalFileName;
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while (buffer.Length < MaxInspectedBytes
               && (read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            buffer.Write(chunk, 0, read);
        }

        return buffer.GetBuffer().AsSpan(0, (int)buffer.Length).IndexOf(Eicar) >= 0
            ? FileScanVerdict.Malicious
            : FileScanVerdict.Clean;
    }
}
