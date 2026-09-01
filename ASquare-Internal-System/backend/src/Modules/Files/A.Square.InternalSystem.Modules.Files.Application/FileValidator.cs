using System.Security.Cryptography;

namespace A.Square.InternalSystem.Modules.Files.Application;

public sealed class FileValidator
{
    private static readonly IReadOnlyDictionary<string, string> KnownContentTypes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = "application/pdf",
            [".png"] = "image/png",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".gif"] = "image/gif",
            [".webp"] = "image/webp",
            [".zip"] = "application/zip",
            [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        };

    private readonly FileUploadPolicy _policy;

    public FileValidator(FileUploadPolicy policy)
    {
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
        if (_policy.MaxFileSizeBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(policy), "The maximum file size must be positive.");
        }

        if (_policy.MaxFileSizeBytes > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(policy),
                "The maximum file size cannot exceed the in-memory scanner contract.");
        }
    }

    public async Task<FileUploadData> ValidateAndBufferAsync(
        string originalFileName,
        string contentType,
        long? declaredSizeBytes,
        Stream content,
        string? displayName,
        string? description,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        var normalizedFileName = ValidateFileName(originalFileName);
        var normalizedContentType = NormalizeContentType(contentType);
        if (declaredSizeBytes is > 0 && declaredSizeBytes.Value > _policy.MaxFileSizeBytes)
        {
            throw new FileTooLargeException();
        }
        var extension = Path.GetExtension(normalizedFileName).ToLowerInvariant();
        if (extension.Length == 0)
        {
            throw new FileValidationException("A file extension is required.");
        }

        if (_policy.AllowedExtensions.Count > 0 && !_policy.AllowedExtensions.Contains(extension))
        {
            throw new FileValidationException("The file extension is not supported.");
        }

        if (_policy.AllowedContentTypes.Count > 0 && !_policy.AllowedContentTypes.Contains(normalizedContentType))
        {
            throw new FileValidationException("The file content type is not supported.");
        }

        var (normalizedDisplayName, normalizedDescription) = ValidateMetadata(displayName, description, normalizedFileName);

        await using var buffer = new MemoryStream();
        var readBuffer = new byte[81_920];
        long totalBytes = 0;
        int bytesRead;
        while ((bytesRead = await content.ReadAsync(readBuffer, cancellationToken)) > 0)
        {
            totalBytes = checked(totalBytes + bytesRead);
            if (totalBytes > _policy.MaxFileSizeBytes)
            {
                throw new FileTooLargeException();
            }

            await buffer.WriteAsync(readBuffer.AsMemory(0, bytesRead), cancellationToken);
        }

        if (declaredSizeBytes is not null && declaredSizeBytes.Value != totalBytes)
        {
            throw new FileValidationException("The declared file size does not match the uploaded content.");
        }

        if (totalBytes == 0)
        {
            throw new FileValidationException("Empty files are not supported.");
        }

        var bytes = buffer.TryGetBuffer(out var segment) && segment.Array is not null && segment.Offset == 0
            ? segment.Array
            : buffer.ToArray();
        var contentSpan = bytes.AsSpan(0, checked((int)totalBytes));
        var sha256Hash = Convert.ToHexString(SHA256.HashData(contentSpan)).ToLowerInvariant();
        ValidateKnownContent(extension, normalizedContentType, contentSpan);

        return new FileUploadData(
            bytes,
            totalBytes,
            sha256Hash,
            normalizedFileName,
            normalizedContentType,
            normalizedDisplayName,
            normalizedDescription);
    }

    public (string DisplayName, string? Description) ValidateMetadata(
        string? displayName,
        string? description,
        string fallbackDisplayName)
    {
        var normalizedDisplayName = string.IsNullOrWhiteSpace(displayName)
            ? fallbackDisplayName
            : displayName.Trim();
        ValidateText(normalizedDisplayName, _policy.MaxDisplayNameLength, "display name");
        var normalizedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (normalizedDescription is not null)
        {
            ValidateText(normalizedDescription, _policy.MaxDescriptionLength, "description");
        }

        return (normalizedDisplayName, normalizedDescription);
    }

    private string ValidateFileName(string value)
    {
        if (string.IsNullOrWhiteSpace(value)
            || value.Length > _policy.MaxOriginalFileNameLength
            || value is "." or ".."
            || value.Contains('/')
            || value.Contains('\\')
            || Path.GetFileName(value) != value
            || value.Any(char.IsControl))
        {
            throw new FileValidationException("The original file name is invalid.");
        }

        return value.Trim();
    }

    private static string NormalizeContentType(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new FileValidationException("A content type is required.");
        }

        var normalized = value.Split(';', 2)[0].Trim().ToLowerInvariant();
        if (normalized.Length == 0 || normalized.Length > 255 || !normalized.Contains('/'))
        {
            throw new FileValidationException("The content type is invalid.");
        }

        return normalized;
    }

    private void ValidateKnownContent(string extension, string contentType, ReadOnlySpan<byte> bytes)
    {
        if (!KnownContentTypes.TryGetValue(extension, out var expectedContentType))
        {
            return;
        }

        if (!string.Equals(expectedContentType, contentType, StringComparison.OrdinalIgnoreCase))
        {
            throw new FileValidationException("The file extension and content type do not agree.");
        }

        if (!HasExpectedSignature(extension, bytes))
        {
            throw new FileValidationException("The file content does not match its declared type.");
        }
    }

    private static bool HasExpectedSignature(string extension, ReadOnlySpan<byte> bytes) => extension switch
    {
        ".pdf" => bytes.AsSpan().StartsWith("%PDF-"u8),
        ".png" => bytes.AsSpan().StartsWith([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
        ".jpg" or ".jpeg" => bytes.AsSpan().StartsWith([0xFF, 0xD8, 0xFF]),
        ".gif" => bytes.AsSpan().StartsWith("GIF"u8),
        ".webp" => bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8),
        ".zip" or ".docx" or ".xlsx" or ".pptx" => bytes.Length >= 4 && bytes.AsSpan(0, 4).SequenceEqual([0x50, 0x4B, 0x03, 0x04]),
        _ => true,
    };

    private static void ValidateText(string value, int maxLength, string label)
    {
        if (value.Length == 0 || value.Length > maxLength || value.Any(char.IsControl))
        {
            throw new FileValidationException($"The {label} is invalid.");
        }
    }
}
