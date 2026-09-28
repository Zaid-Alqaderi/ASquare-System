using System.Collections.Concurrent;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.Profiles.Application;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Profiles.Infrastructure;

/// <summary>
/// Avatars under <c>{storage root}/avatars</c>. The file name is the employee id plus an extension from a fixed
/// allowlist, so no client-supplied text ever reaches the path.
/// </summary>
public sealed class LocalProfileAvatarStore(IOptions<FileStorageOptions> options) : IProfileAvatarStore
{
    private const string DirectoryName = "avatars";

    // One writer per employee at a time, so two concurrent saves with different extensions cannot leave two files.
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> Locks = new();

    public Task<ProfileAvatarFile?> OpenAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        var directory = AvatarDirectory();
        if (!Directory.Exists(directory))
        {
            return Task.FromResult<ProfileAvatarFile?>(null);
        }

        // If a crash ever left two, the newest is the one the user saved last.
        var current = ExistingFiles(directory, employeeId)
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .FirstOrDefault();
        if (current is null)
        {
            return Task.FromResult<ProfileAvatarFile?>(null);
        }

        try
        {
            Stream stream = new FileStream(
                current.FullName,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read | FileShare.Delete,
                bufferSize: 81_920,
                options: FileOptions.Asynchronous | FileOptions.SequentialScan);
            var extension = current.Extension.TrimStart('.');
            return Task.FromResult<ProfileAvatarFile?>(new ProfileAvatarFile(
                stream,
                ProfileAvatarPolicy.ContentTypeByExtension[extension],
                new DateTimeOffset(current.LastWriteTimeUtc, TimeSpan.Zero),
                stream.Length));
        }
        catch (FileNotFoundException)
        {
            // Replaced between listing and opening.
            return Task.FromResult<ProfileAvatarFile?>(null);
        }
    }

    public async Task<ProfileAvatarSaveResult> SaveAsync(
        Guid employeeId,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        // Read one byte past the limit so an oversized upload is detected without buffering all of it.
        var buffer = new MemoryStream();
        var chunk = new byte[81_920];
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > ProfileAvatarPolicy.MaxBytes)
            {
                return new ProfileAvatarSaveResult.TooLarge();
            }
        }

        if (buffer.Length == 0)
        {
            return new ProfileAvatarSaveResult.Invalid("file is required and must not be empty.");
        }

        if (!ProfileAvatarPolicy.TryDetectExtension(
                buffer.GetBuffer().AsSpan(0, (int)Math.Min(buffer.Length, ProfileAvatarPolicy.HeaderLength)),
                out var extension))
        {
            return new ProfileAvatarSaveResult.Invalid("file must be a PNG, JPEG or WebP image.");
        }

        var directory = AvatarDirectory();
        Directory.CreateDirectory(directory);
        var target = Path.Combine(directory, $"{employeeId:D}.{extension}");

        var gate = Locks.GetOrAdd(employeeId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            var temp = Path.Combine(directory, $".{Guid.NewGuid():N}.partial");
            try
            {
                await using (var file = new FileStream(
                                 temp,
                                 FileMode.CreateNew,
                                 FileAccess.Write,
                                 FileShare.None,
                                 bufferSize: 81_920,
                                 options: FileOptions.Asynchronous))
                {
                    buffer.Position = 0;
                    await buffer.CopyToAsync(file, cancellationToken);
                    await file.FlushAsync(cancellationToken);
                }

                // Replace in one step, so the previous avatar stays readable until the new one is in place.
                File.Move(temp, target, overwrite: true);
            }
            catch
            {
                TryDelete(temp);
                throw;
            }

            // A different extension is not overwritten by the move above, so the old file is removed explicitly.
            foreach (var stale in ExistingFiles(directory, employeeId).Where(file => file.FullName != target))
            {
                TryDelete(stale.FullName);
            }
        }
        finally
        {
            gate.Release();
        }

        return new ProfileAvatarSaveResult.Success();
    }

    private string AvatarDirectory()
    {
        var root = options.Value.ResolvedRootFullPath;
        if (string.IsNullOrWhiteSpace(root))
        {
            throw new InvalidOperationException("FileStorage root path could not be resolved.");
        }

        return Path.Combine(root, DirectoryName);
    }

    private static IEnumerable<FileInfo> ExistingFiles(string directory, Guid employeeId) =>
        ProfileAvatarPolicy.ContentTypeByExtension.Keys
            .Select(extension => new FileInfo(Path.Combine(directory, $"{employeeId:D}.{extension}")))
            .Where(file => file.Exists);

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
