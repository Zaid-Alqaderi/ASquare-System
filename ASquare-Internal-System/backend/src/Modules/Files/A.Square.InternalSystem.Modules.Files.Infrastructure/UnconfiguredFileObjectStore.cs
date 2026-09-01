using A.Square.InternalSystem.Modules.Files.Application;

namespace A.Square.InternalSystem.Modules.Files.Infrastructure;

public sealed class UnconfiguredFileObjectStore : IFileObjectStore
{
    public string ContainerName => "unconfigured";

    public Task UploadAsync(string containerName, string blobKey, Stream content, string contentType, long sizeBytes, string sha256Hash, CancellationToken cancellationToken) =>
        throw new FileDependencyUnavailableException("Private Blob storage is not configured.");

    public Task<bool> ExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken) =>
        throw new FileDependencyUnavailableException("Private Blob storage is not configured.");

    public Task<Stream> OpenReadAsync(string containerName, string blobKey, CancellationToken cancellationToken) =>
        throw new FileDependencyUnavailableException("Private Blob storage is not configured.");

    public Task DeleteIfExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken) => Task.CompletedTask;
}
