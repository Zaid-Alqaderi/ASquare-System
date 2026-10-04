using A.Square.InternalSystem.FileStorage.Application;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>
/// Process-local stand-in for Backblaze B2 so functional tests round-trip uploads without real credentials.
/// </summary>
public sealed class InMemoryFileObjectStore : IFileObjectStore
{
    private readonly Dictionary<(string Container, string Key), byte[]> _files = [];
    private readonly object _gate = new();

    public string ContainerName { get; } = "internal-files";

    public int ObjectCount
    {
        get
        {
            lock (_gate)
            {
                return _files.Count;
            }
        }
    }

    public async Task UploadAsync(
        string containerName,
        string blobKey,
        Stream content,
        string contentType,
        long sizeBytes,
        string sha256Hash,
        CancellationToken cancellationToken)
    {
        _ = contentType;
        _ = sizeBytes;
        _ = sha256Hash;
        using var destination = new MemoryStream();
        await content.CopyToAsync(destination, cancellationToken);
        lock (_gate)
        {
            _files[(containerName, blobKey)] = destination.ToArray();
        }
    }

    public Task<bool> ExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            return Task.FromResult(_files.ContainsKey((containerName, blobKey)));
        }
    }

    public Task<Stream> OpenReadAsync(string containerName, string blobKey, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (!_files.TryGetValue((containerName, blobKey), out var content))
            {
                throw new FileStorageNotFoundException();
            }

            return Task.FromResult<Stream>(new MemoryStream(content, writable: false));
        }
    }

    public Task DeleteIfExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _files.Remove((containerName, blobKey));
        }

        return Task.CompletedTask;
    }
}
