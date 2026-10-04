namespace A.Square.InternalSystem.Profiles.Application;

/// <summary>
/// What an avatar upload may be. The type is decided from the file's own leading bytes, never from the client's
/// file name or Content-Type, and only raster formats are accepted (no SVG, which can carry script).
/// </summary>
public static class ProfileAvatarPolicy
{
    public const int MaxBytes = 2 * 1024 * 1024;

    /// <summary>Bytes needed to tell the supported formats apart.</summary>
    public const int HeaderLength = 12;

    public static readonly IReadOnlyDictionary<string, string> ContentTypeByExtension =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["png"] = "image/png",
            ["jpg"] = "image/jpeg",
            ["webp"] = "image/webp",
        };

    public static bool TryDetectExtension(ReadOnlySpan<byte> header, out string extension)
    {
        if (header.Length >= 8 &&
            header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            extension = "png";
            return true;
        }

        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
        {
            extension = "jpg";
            return true;
        }

        if (header.Length >= 12 &&
            header[..4].SequenceEqual("RIFF"u8) &&
            header[8..12].SequenceEqual("WEBP"u8))
        {
            extension = "webp";
            return true;
        }

        extension = string.Empty;
        return false;
    }
}

public sealed record ProfileAvatarFile(Stream Content, string ContentType, DateTimeOffset LastModified, long Length);

public abstract record ProfileAvatarSaveResult
{
    public sealed record Success : ProfileAvatarSaveResult;
    public sealed record TooLarge : ProfileAvatarSaveResult;
    public sealed record Invalid(string Detail) : ProfileAvatarSaveResult;
}

/// <summary>
/// One avatar per employee, kept at a fixed object-store key (<c>avatars/{employeeId}.{ext}</c>) and overwritten
/// in place: saving replaces the previous image and no earlier copy is retained.
/// </summary>
public interface IProfileAvatarStore
{
    /// <summary>The caller owns (and must dispose) the returned stream. Null when the employee has no avatar.</summary>
    Task<ProfileAvatarFile?> OpenAsync(Guid employeeId, CancellationToken cancellationToken = default);

    Task<ProfileAvatarSaveResult> SaveAsync(Guid employeeId, Stream content, CancellationToken cancellationToken = default);
}
