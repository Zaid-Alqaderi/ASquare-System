using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.Profiles.Application;

namespace A.Square.InternalSystem.Profiles.Infrastructure;

/// <summary>
/// One avatar per employee in the shared Backblaze B2 object store under the <c>avatars</c> container.
/// The blob key is the employee id plus an extension from a fixed allowlist, so no client-supplied text
/// ever reaches the object key.
/// </summary>
public sealed class ObjectStoreProfileAvatarStore(IFileObjectStore objectStore) : IProfileAvatarStore
{
    /// <summary>Object-store container (leading key segment) for profile avatars.</summary>
    public const string StorageContainer = "avatars";

    // One writer per employee at a time, so two concurrent saves with different extensions cannot leave two objects.
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> Locks = new();

    public async Task<ProfileAvatarFile?> OpenAsync(Guid employeeId, CancellationToken cancellationToken = default)
    {
        foreach (var (extension, contentType) in ProfileAvatarPolicy.ContentTypeByExtension)
        {
            var blobKey = BlobKey(employeeId, extension);
            if (!await objectStore.ExistsAsync(StorageContainer, blobKey, cancellationToken))
            {
                continue;
            }

            try
            {
                await using var source = await objectStore.OpenReadAsync(StorageContainer, blobKey, cancellationToken);
                var buffer = new MemoryStream();
                await source.CopyToAsync(buffer, cancellationToken);
                buffer.Position = 0;
                return new ProfileAvatarFile(
                    buffer,
                    contentType,
                    ContentAddressedLastModified(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)),
                    buffer.Length);
            }
            catch (FileStorageNotFoundException)
            {
                // Replaced between Exists and Open.
            }
        }

        return null;
    }

    public async Task<ProfileAvatarSaveResult> SaveAsync(
        Guid employeeId,
        Stream content,
        CancellationToken cancellationToken = default)
    {
        // Read one byte past the limit so an oversized upload is detected without buffering more than needed.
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

        var contentType = ProfileAvatarPolicy.ContentTypeByExtension[extension];
        var sha256Hash = Convert.ToHexString(SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)))
            .ToLowerInvariant();
        var targetKey = BlobKey(employeeId, extension);

        var gate = Locks.GetOrAdd(employeeId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            buffer.Position = 0;
            await objectStore.UploadAsync(
                StorageContainer,
                targetKey,
                buffer,
                contentType,
                buffer.Length,
                sha256Hash,
                cancellationToken);

            // A different extension is not overwritten by the upload above, so the old object is removed explicitly.
            foreach (var otherExtension in ProfileAvatarPolicy.ContentTypeByExtension.Keys)
            {
                if (otherExtension == extension)
                {
                    continue;
                }

                await objectStore.DeleteIfExistsAsync(
                    StorageContainer,
                    BlobKey(employeeId, otherExtension),
                    cancellationToken);
            }
        }
        finally
        {
            gate.Release();
        }

        return new ProfileAvatarSaveResult.Success();
    }

    private static string BlobKey(Guid employeeId, string extension) => $"{employeeId:D}.{extension}";

    /// <summary>
    /// Stable Last-Modified derived from content bytes so ETags stay consistent across opens without a
    /// separate metadata round-trip.
    /// </summary>
    private static DateTimeOffset ContentAddressedLastModified(ReadOnlySpan<byte> content)
    {
        var hash = SHA256.HashData(content);
        var raw = BinaryPrimitives.ReadInt64LittleEndian(hash);
        var span = DateTimeOffset.UnixEpoch.AddYears(200).UtcTicks - DateTimeOffset.UnixEpoch.UtcTicks;
        var ticks = (raw & long.MaxValue) % span;
        return DateTimeOffset.UnixEpoch.AddTicks(ticks);
    }
}
