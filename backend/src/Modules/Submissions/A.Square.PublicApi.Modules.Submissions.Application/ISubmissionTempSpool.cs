namespace A.Square.PublicApi.Modules.Submissions.Application;

public interface ISubmissionTempSpool : IAsyncDisposable
{
    string DirectoryPath { get; }

    Task<SpoolWriteHandle> CreateWritableFileAsync(CancellationToken cancellationToken);
}

public sealed class SpoolWriteHandle : IAsyncDisposable
{
    private readonly FileStream _stream;
    private bool _disposed;

    public SpoolWriteHandle(string path, FileStream stream)
    {
        Path = path;
        _stream = stream;
    }

    public string Path { get; }

    public Stream Stream => _stream;

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await _stream.DisposeAsync();
    }
}
