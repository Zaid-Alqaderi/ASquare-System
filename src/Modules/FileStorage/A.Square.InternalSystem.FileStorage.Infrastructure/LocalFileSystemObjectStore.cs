using A.Square.InternalSystem.FileStorage.Application;

namespace A.Square.InternalSystem.FileStorage.Infrastructure;

public sealed class LocalFileSystemObjectStore : IFileObjectStore
{
    private readonly string _rootDirectory;

    public LocalFileSystemObjectStore(string rootDirectory, string containerName)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory))
        {
            throw new ArgumentException("A root directory is required.", nameof(rootDirectory));
        }

        _rootDirectory = Path.GetFullPath(rootDirectory);
        ContainerName = containerName;
    }

    public string ContainerName { get; }

    public async Task UploadAsync(
        string containerName,
        string blobKey,
        Stream content,
        string contentType,
        long sizeBytes,
        string sha256Hash,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        _ = contentType;
        _ = sizeBytes;
        _ = sha256Hash;

        var target = ResolveObjectPath(containerName, blobKey);
        EnsurePathHasNoReparsePoint(Path.GetDirectoryName(target)!);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);

        var tempPath = Path.Combine(
            Path.GetDirectoryName(target)!,
            $".{Guid.NewGuid():N}.partial");
        try
        {
            await using (var file = new FileStream(
                             tempPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 81_920,
                             options: FileOptions.Asynchronous))
            {
                await content.CopyToAsync(file, cancellationToken);
                await file.FlushAsync(cancellationToken);
            }

            File.Move(tempPath, target, overwrite: false);
        }
        catch
        {
            // Only the partial temp file is ours to remove: a failed move onto an existing object must
            // never delete that object.
            TryDelete(tempPath);
            throw;
        }
    }

    public Task<bool> ExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken)
    {
        var target = ResolveObjectPath(containerName, blobKey);
        return Task.FromResult(File.Exists(target));
    }

    public Task<Stream> OpenReadAsync(string containerName, string blobKey, CancellationToken cancellationToken)
    {
        var target = ResolveObjectPath(containerName, blobKey);
        if (!File.Exists(target))
        {
            throw new FileStorageNotFoundException();
        }

        Stream stream = new FileStream(
            target,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read | FileShare.Delete,
            bufferSize: 81_920,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult(stream);
    }

    public Task DeleteIfExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken)
    {
        var target = ResolveObjectPath(containerName, blobKey);
        TryDelete(target);
        return Task.CompletedTask;
    }

    private string ResolveObjectPath(string containerName, string blobKey)
    {
        if (string.IsNullOrWhiteSpace(blobKey) ||
            blobKey.Contains("..", StringComparison.Ordinal) ||
            Path.IsPathRooted(blobKey) ||
            blobKey.Contains(':', StringComparison.Ordinal))
        {
            throw new ArgumentException("Blob key is invalid.", nameof(blobKey));
        }

        var containerRoot = Path.GetFullPath(Path.Combine(_rootDirectory, containerName));
        if (!IsStrictlyUnderRoot(_rootDirectory, containerRoot))
        {
            throw new FileStorageConsistencyException(
                new InvalidOperationException("Container path escaped the storage root."),
                new InvalidOperationException("Container path escaped the storage root."));
        }

        EnsurePathHasNoReparsePoint(_rootDirectory);
        EnsurePathHasNoReparsePoint(containerRoot);

        var objectPath = Path.GetFullPath(Path.Combine(containerRoot, blobKey.Replace('/', Path.DirectorySeparatorChar)));
        if (!IsStrictlyUnderRoot(containerRoot, objectPath))
        {
            throw new FileStorageConsistencyException(
                new InvalidOperationException("Object path escaped the container root."),
                new InvalidOperationException("Object path escaped the container root."));
        }

        return objectPath;
    }

    private static bool IsStrictlyUnderRoot(string root, string candidate)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var normalizedRoot = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                             + Path.DirectorySeparatorChar;
        return candidate.Equals(root, comparison) ||
               candidate.StartsWith(normalizedRoot, comparison);
    }

    private static void EnsurePathHasNoReparsePoint(string path)
    {
        if (!Directory.Exists(path) && !File.Exists(path))
        {
            var parent = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(parent) && parent != path)
            {
                EnsurePathHasNoReparsePoint(parent);
            }

            return;
        }

        var attributes = File.GetAttributes(path);
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            throw new FileStorageConsistencyException(
                new InvalidOperationException("Reparse points are not permitted in the storage root."),
                new InvalidOperationException("Reparse points are not permitted in the storage root."));
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
