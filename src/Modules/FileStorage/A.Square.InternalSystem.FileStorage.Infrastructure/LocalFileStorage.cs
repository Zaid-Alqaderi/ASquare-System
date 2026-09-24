using A.Square.InternalSystem.FileStorage;
using A.Square.InternalSystem.FileStorage.Application;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.FileStorage.Infrastructure;

public sealed class LocalFileStorage : IFileStorage
{
    private readonly string _rootFullPath;
    private readonly TimeProvider _timeProvider;

    public LocalFileStorage(IOptions<FileStorageOptions> options, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(timeProvider);

        var root = options.Value.ResolvedRootFullPath;
        if (string.IsNullOrWhiteSpace(root))
        {
            throw new InvalidOperationException("File storage root path has not been configured.");
        }

        _rootFullPath = root;
        _timeProvider = timeProvider;
        Directory.CreateDirectory(_rootFullPath);
    }

    internal LocalFileStorage(string rootFullPath, TimeProvider timeProvider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootFullPath);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _rootFullPath = Path.GetFullPath(rootFullPath);
        _timeProvider = timeProvider;
        Directory.CreateDirectory(_rootFullPath);
    }

    public async Task<StoredFile> SaveAsync(
        Stream content,
        string fileName,
        string? relativeDirectory = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        var originalFileName = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(originalFileName))
        {
            throw new ArgumentException("File name is invalid.", nameof(fileName));
        }

        StoragePathGuard.EnsureSafeRelativePath(relativeDirectory, nameof(relativeDirectory));

        var destinationDirectory = string.IsNullOrWhiteSpace(relativeDirectory)
            ? _rootFullPath
            : StoragePathGuard.CombineAndEnsureUnderRoot(_rootFullPath, relativeDirectory);

        Directory.CreateDirectory(destinationDirectory);

        var extension = Path.GetExtension(originalFileName);
        var id = Guid.NewGuid();
        var storedFileName = $"{id:N}{extension}";
        var absolutePath = Path.GetFullPath(Path.Combine(destinationDirectory, storedFileName));
        StoragePathGuard.EnsureUnderRoot(_rootFullPath, absolutePath);

        try
        {
            await using var fileStream = new FileStream(
                absolutePath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true);
            await content.CopyToAsync(fileStream, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            try
            {
                File.Delete(absolutePath);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }

            throw;
        }

        var fileInfo = new FileInfo(absolutePath);
        var relativePath = StoragePathGuard.ToStorageRelativePath(_rootFullPath, absolutePath);

        return new StoredFile
        {
            Id = id,
            OriginalFileName = originalFileName,
            StoredFileName = storedFileName,
            RelativePath = relativePath,
            Size = fileInfo.Length,
            ContentType = ContentTypeResolver.FromFileName(originalFileName),
            CreatedAt = _timeProvider.GetUtcNow(),
        };
    }

    public async Task<StoredFolder> SaveFolderAsync(
        string sourceDirectory,
        string? relativeDirectory = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceDirectory);
        StoragePathGuard.EnsureSafeRelativePath(relativeDirectory, nameof(relativeDirectory));

        if (!Directory.Exists(sourceDirectory))
        {
            throw new DirectoryNotFoundException($"Source directory was not found: {sourceDirectory}");
        }

        var sourceFullPath = Path.GetFullPath(sourceDirectory);
        var sourceFolderName = new DirectoryInfo(sourceFullPath).Name;
        if (string.IsNullOrWhiteSpace(sourceFolderName))
        {
            throw new ArgumentException("Source directory name is invalid.", nameof(sourceDirectory));
        }

        var destinationParent = string.IsNullOrWhiteSpace(relativeDirectory)
            ? _rootFullPath
            : StoragePathGuard.CombineAndEnsureUnderRoot(_rootFullPath, relativeDirectory);

        Directory.CreateDirectory(destinationParent);

        var destinationFolderName = sourceFolderName;
        var destinationFullPath = Path.GetFullPath(Path.Combine(destinationParent, destinationFolderName));
        if (Directory.Exists(destinationFullPath) || File.Exists(destinationFullPath))
        {
            destinationFolderName = $"{sourceFolderName}-{Guid.NewGuid():N}";
            destinationFullPath = Path.GetFullPath(Path.Combine(destinationParent, destinationFolderName));
        }

        StoragePathGuard.EnsureUnderRoot(_rootFullPath, destinationFullPath);
        Directory.CreateDirectory(destinationFullPath);

        var files = new List<StoredFile>();
        long totalSize = 0;

        foreach (var sourceFile in Directory.EnumerateFiles(sourceFullPath, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var relativeWithinSource = Path.GetRelativePath(sourceFullPath, sourceFile);
            var targetFilePath = Path.GetFullPath(Path.Combine(destinationFullPath, relativeWithinSource));
            StoragePathGuard.EnsureUnderRoot(_rootFullPath, targetFilePath);

            var targetDirectory = Path.GetDirectoryName(targetFilePath);
            if (!string.IsNullOrEmpty(targetDirectory))
            {
                Directory.CreateDirectory(targetDirectory);
            }

            await using (var readStream = new FileStream(sourceFile, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true))
            await using (var writeStream = new FileStream(targetFilePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                await readStream.CopyToAsync(writeStream, cancellationToken).ConfigureAwait(false);
            }

            var fileInfo = new FileInfo(targetFilePath);
            var fileName = Path.GetFileName(sourceFile);
            var relativePath = StoragePathGuard.ToStorageRelativePath(_rootFullPath, targetFilePath);

            var storedFile = new StoredFile
            {
                Id = Guid.NewGuid(),
                OriginalFileName = fileName,
                StoredFileName = fileName,
                RelativePath = relativePath,
                Size = fileInfo.Length,
                ContentType = ContentTypeResolver.FromFileName(fileName),
                CreatedAt = _timeProvider.GetUtcNow(),
            };

            files.Add(storedFile);
            totalSize += fileInfo.Length;
        }

        EnsureEmptyDirectories(sourceFullPath, destinationFullPath);

        var folderRelativePath = StoragePathGuard.ToStorageRelativePath(_rootFullPath, destinationFullPath);

        return new StoredFolder
        {
            RelativePath = folderRelativePath,
            FileCount = files.Count,
            TotalSize = totalSize,
            Files = files,
        };
    }

    public Task<Stream> OpenReadAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);

        var absolutePath = StoragePathGuard.ResolveRelativePathUnderRoot(_rootFullPath, relativePath);
        if (!File.Exists(absolutePath))
        {
            throw new FileNotFoundException("The storage file does not exist.", relativePath);
        }

        Stream stream = new FileStream(absolutePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
        return Task.FromResult(stream);
    }

    public Task<bool> ExistsAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);

        try
        {
            StoragePathGuard.EnsureSafeRelativePath(relativePath, nameof(relativePath));
            var absolutePath = StoragePathGuard.CombineAndEnsureUnderRoot(_rootFullPath, relativePath);
            return Task.FromResult(File.Exists(absolutePath) || Directory.Exists(absolutePath));
        }
        catch (ArgumentException)
        {
            return Task.FromResult(false);
        }
    }

    public Task DeleteAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);

        var absolutePath = StoragePathGuard.ResolveRelativePathUnderRoot(_rootFullPath, relativePath);

        if (File.Exists(absolutePath))
        {
            File.Delete(absolutePath);
            return Task.CompletedTask;
        }

        if (Directory.Exists(absolutePath))
        {
            Directory.Delete(absolutePath, recursive: true);
            return Task.CompletedTask;
        }

        throw new FileNotFoundException("The storage path does not exist.", relativePath);
    }

    private static void EnsureEmptyDirectories(string sourceRoot, string destinationRoot)
    {
        foreach (var sourceDir in Directory.EnumerateDirectories(sourceRoot, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceRoot, sourceDir);
            var targetDir = Path.Combine(destinationRoot, relative);
            Directory.CreateDirectory(targetDir);
        }
    }
}
