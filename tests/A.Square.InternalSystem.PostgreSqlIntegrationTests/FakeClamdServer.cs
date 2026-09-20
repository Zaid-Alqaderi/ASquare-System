using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>
/// Minimal clamd stand-in speaking the INSTREAM wire protocol, so the scanner client can be tested
/// without a ClamAV daemon. Real clamd behavior is covered separately by an opt-in test.
/// </summary>
public sealed class FakeClamdServer : IAsyncDisposable
{
    public enum Behavior
    {
        Normal,
        ReplyError,
        NeverReply,
        CloseImmediately,
    }

    private static readonly byte[] Eicar =
        "X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*"u8.ToArray();

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Behavior _behavior;
    private readonly Task _acceptLoop;
    private int _disposed;

    public FakeClamdServer(Behavior behavior = Behavior.Normal)
    {
        _behavior = behavior;
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptLoop = Task.Run(AcceptLoopAsync);
    }

    public int Port { get; }

    /// <summary>Payloads reassembled from the INSTREAM chunks, one entry per connection.</summary>
    public ConcurrentQueue<byte[]> ReceivedStreams { get; } = new();

    public static int UnusedPort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private async Task AcceptLoopAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                _ = Task.Run(() => HandleAsync(client));
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task HandleAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                if (_behavior == Behavior.CloseImmediately)
                {
                    return;
                }

                await using var stream = client.GetStream();
                await ReadCommandAsync(stream);
                using var payload = new MemoryStream();
                var prefix = new byte[4];
                while (true)
                {
                    await stream.ReadExactlyAsync(prefix, _stop.Token);
                    var length = BinaryPrimitives.ReadInt32BigEndian(prefix);
                    if (length == 0)
                    {
                        break;
                    }

                    var chunk = new byte[length];
                    await stream.ReadExactlyAsync(chunk, _stop.Token);
                    payload.Write(chunk);
                }

                ReceivedStreams.Enqueue(payload.ToArray());
                if (_behavior == Behavior.NeverReply)
                {
                    await Task.Delay(Timeout.Infinite, _stop.Token);
                }

                var reply = _behavior == Behavior.ReplyError
                    ? "INSTREAM size limit exceeded. ERROR"
                    : payload.ToArray().AsSpan().IndexOf(Eicar) >= 0
                        ? "stream: Eicar-Test-Signature FOUND"
                        : "stream: OK";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(reply + "\0"), _stop.Token);
            }
            catch (Exception exception) when (exception is IOException or OperationCanceledException or EndOfStreamException)
            {
            }
        }
    }

    private async Task ReadCommandAsync(NetworkStream stream)
    {
        var one = new byte[1];
        var command = new StringBuilder();
        while (true)
        {
            await stream.ReadExactlyAsync(one, _stop.Token);
            if (one[0] == 0)
            {
                break;
            }

            command.Append((char)one[0]);
        }

        if (command.ToString() != "zINSTREAM")
        {
            throw new IOException($"Unexpected clamd command '{command}'.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        await _stop.CancelAsync();
        _listener.Stop();
        await _acceptLoop;
        _stop.Dispose();
    }
}
