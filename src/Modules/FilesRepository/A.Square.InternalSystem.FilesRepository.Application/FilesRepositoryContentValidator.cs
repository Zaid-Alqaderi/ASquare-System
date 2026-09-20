using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace A.Square.InternalSystem.FilesRepository.Application;

public sealed record ValidatedUploadContent(
    string TemporaryFilePath,
    long SizeBytes,
    string Sha256Hash,
    string OriginalFileName,
    string ContentType,
    string DisplayName,
    string? Description);

public static class FilesRepositoryContentValidator
{
    public static async Task<(ValidatedUploadContent? Result, string? Error, bool TooLarge)> ValidateUploadAsync(
        string originalFileName,
        string contentType,
        long? declaredSizeBytes,
        Stream content,
        string? displayName,
        string? description,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (!TryNormalizeOriginalFileName(originalFileName, out var normalizedFileName, out var fileNameError))
        {
            return (null, fileNameError, false);
        }

        if (!TryNormalizeContentType(contentType, out var normalizedContentType, out var contentTypeError))
        {
            return (null, contentTypeError, false);
        }

        if (declaredSizeBytes is > FilesRepositoryUploadPolicy.MaxFileSizeBytes)
        {
            return (null, "Content exceeds the 100 MiB limit.", true);
        }

        var extension = Path.GetExtension(normalizedFileName).ToLowerInvariant();
        if (extension.Length == 0 ||
            !FilesRepositoryUploadPolicy.ExtensionContentTypes.TryGetValue(extension, out var expectedContentType))
        {
            return (null, "The file extension is not supported.", false);
        }

        if (!string.Equals(expectedContentType, normalizedContentType, StringComparison.Ordinal))
        {
            return (null, "The file extension and content type do not agree.", false);
        }

        if (!TryNormalizeMetadata(displayName, description, normalizedFileName, out var normalizedDisplayName, out var normalizedDescription, out var metadataError))
        {
            return (null, metadataError, false);
        }

        var tempDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "A-Square-InternalSystem",
            "upload-temp");
        Directory.CreateDirectory(tempDirectory);
        var tempPath = Path.Combine(tempDirectory, $"{Guid.NewGuid():N}.upload");

        try
        {
            long totalBytes = 0;
            await using var tempStream = new FileStream(
                tempPath,
                FileMode.CreateNew,
                FileAccess.ReadWrite,
                FileShare.None,
                bufferSize: 81_920,
                options: FileOptions.Asynchronous);

            using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[81_920];
            int read;
            while ((read = await content.ReadAsync(buffer, cancellationToken)) > 0)
            {
                totalBytes = checked(totalBytes + read);
                if (totalBytes > FilesRepositoryUploadPolicy.MaxFileSizeBytes)
                {
                    TryDelete(tempPath);
                    return (null, "Content exceeds the 100 MiB limit.", true);
                }

                hasher.AppendData(buffer.AsSpan(0, read));
                await tempStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }

            if (declaredSizeBytes is not null && declaredSizeBytes.Value != totalBytes)
            {
                TryDelete(tempPath);
                return (null, "The declared file size does not match the uploaded content.", false);
            }

            if (totalBytes == 0)
            {
                TryDelete(tempPath);
                return (null, "Empty files are not supported.", false);
            }

            tempStream.Position = 0;
            if (!await ValidateSignatureAsync(extension, tempStream, cancellationToken))
            {
                TryDelete(tempPath);
                return (null, "The file content does not match its declared type.", false);
            }

            var sha256Hash = Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();

            return (
                new ValidatedUploadContent(
                    tempPath,
                    totalBytes,
                    sha256Hash,
                    normalizedFileName,
                    normalizedContentType,
                    normalizedDisplayName,
                    normalizedDescription),
                null,
                false);
        }
        catch
        {
            TryDelete(tempPath);
            throw;
        }
    }

    public static void TryDeleteTemporaryUpload(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        TryDelete(path);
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

    public static bool TryNormalizeMetadataUpdate(
        string? displayName,
        string? description,
        out string? normalizedDisplayName,
        out string? normalizedDescription,
        out string? error)
    {
        normalizedDisplayName = displayName is null ? null : FilesRepositoryFieldNormalization.CanonicalTrimToNull(displayName);
        normalizedDescription = FilesRepositoryFieldNormalization.CanonicalTrimToNull(description);
        error = null;

        if (displayName is not null && normalizedDisplayName is null)
        {
            error = "Display name cannot be empty.";
            return false;
        }

        if (normalizedDisplayName is not null &&
            FilesRepositoryFieldNormalization.UnicodeScalarCount(normalizedDisplayName) > FilesRepositoryUploadPolicy.MaxDisplayNameLength)
        {
            error = "Display name must not exceed 255 Unicode scalar values.";
            return false;
        }

        if (normalizedDescription is not null &&
            FilesRepositoryFieldNormalization.UnicodeScalarCount(normalizedDescription) > FilesRepositoryUploadPolicy.MaxDescriptionLength)
        {
            error = "Description must not exceed 4000 Unicode scalar values.";
            return false;
        }

        return true;
    }

    private static bool TryNormalizeOriginalFileName(string value, out string normalized, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(value)
            || value.Length > FilesRepositoryUploadPolicy.MaxOriginalFileNameLength
            || value is "." or ".."
            || value.Contains('/')
            || value.Contains('\\')
            || Path.GetFileName(value) != value
            || value.Any(char.IsControl)
            || value != value.Trim()
            || value.EndsWith('.'))
        {
            normalized = string.Empty;
            error = "The original file name is invalid.";
            return false;
        }

        normalized = value;
        return true;
    }

    private static bool TryNormalizeContentType(string value, out string normalized, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            normalized = string.Empty;
            error = "A content type is required.";
            return false;
        }

        normalized = value.Split(';', 2)[0].Trim().ToLowerInvariant();
        if (normalized.Length == 0 || normalized.Length > 255 || !normalized.Contains('/'))
        {
            error = "The content type is invalid.";
            return false;
        }

        return true;
    }

    private static bool TryNormalizeMetadata(
        string? displayName,
        string? description,
        string fallbackDisplayName,
        out string normalizedDisplayName,
        out string? normalizedDescription,
        out string? error)
    {
        normalizedDisplayName = FilesRepositoryFieldNormalization.CanonicalTrimToNull(displayName) ?? fallbackDisplayName;
        normalizedDescription = FilesRepositoryFieldNormalization.CanonicalTrimToNull(description);
        error = null;

        if (FilesRepositoryFieldNormalization.UnicodeScalarCount(normalizedDisplayName) > FilesRepositoryUploadPolicy.MaxDisplayNameLength)
        {
            error = "Display name must not exceed 255 Unicode scalar values.";
            return false;
        }

        if (normalizedDescription is not null &&
            FilesRepositoryFieldNormalization.UnicodeScalarCount(normalizedDescription) > FilesRepositoryUploadPolicy.MaxDescriptionLength)
        {
            error = "Description must not exceed 4000 Unicode scalar values.";
            return false;
        }

        return true;
    }

    private static async Task<bool> ValidateSignatureAsync(
        string extension,
        Stream stream,
        CancellationToken cancellationToken)
    {
        var header = new byte[12];
        var read = await stream.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        var span = header.AsSpan(0, read);

        var basic = extension switch
        {
            ".pdf" => span.StartsWith("%PDF-"u8),
            ".png" => span.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }),
            ".jpg" or ".jpeg" => span.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }),
            ".webp" => read >= 12 &&
                       span[..4].SequenceEqual("RIFF"u8) &&
                       span[8..12].SequenceEqual("WEBP"u8),
            ".txt" or ".csv" => LooksLikeText(span),
            ".docx" or ".xlsx" or ".pptx" => read >= 4 &&
                span[..4].SequenceEqual(new byte[] { 0x50, 0x4B, 0x03, 0x04 }),
            _ => false,
        };

        if (!basic)
        {
            return false;
        }

        if (extension is ".docx" or ".xlsx" or ".pptx")
        {
            stream.Position = 0;
            return ValidateOfficeOpenXmlPackage(extension, stream);
        }

        if (extension is ".txt" or ".csv")
        {
            stream.Position = 0;
            return await LooksLikeTextStreamAsync(stream, cancellationToken);
        }

        return true;
    }

    private static bool LooksLikeText(ReadOnlySpan<byte> header)
    {
        if (header.IndexOf((byte)0) >= 0)
        {
            return false;
        }

        // Reject common binary signatures that were merely renamed.
        if (header.StartsWith("%PDF-"u8) ||
            header.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47 }) ||
            header.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }) ||
            header.StartsWith(new byte[] { 0x50, 0x4B, 0x03, 0x04 }) ||
            (header.Length >= 4 && header[..4].SequenceEqual("RIFF"u8)))
        {
            return false;
        }

        return true;
    }

    private static async Task<bool> LooksLikeTextStreamAsync(Stream stream, CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];
        var total = 0;
        int read;
        while ((read = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), cancellationToken)) > 0)
        {
            total += read;
            if (total == buffer.Length)
            {
                break;
            }
        }

        if (total == 0)
        {
            return false;
        }

        var sample = buffer.AsSpan(0, total);
        if (sample.IndexOf((byte)0) >= 0)
        {
            return false;
        }

        var controlCount = 0;
        foreach (var value in sample)
        {
            if (value is < 0x09 or (> 0x0D and < 0x20))
            {
                controlCount++;
            }
        }

        return controlCount * 20 < total;
    }

    private static bool ValidateOfficeOpenXmlPackage(string extension, Stream stream)
    {
        try
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            if (archive.GetEntry("[Content_Types].xml") is null)
            {
                return false;
            }

            var requiredPrefix = extension switch
            {
                ".docx" => "word/",
                ".xlsx" => "xl/",
                ".pptx" => "ppt/",
                _ => null,
            };
            if (requiredPrefix is null)
            {
                return false;
            }

            var hasFamilyEntry = archive.Entries.Any(entry =>
                entry.FullName.StartsWith(requiredPrefix, StringComparison.OrdinalIgnoreCase));
            if (!hasFamilyEntry)
            {
                return false;
            }

            // Reject obvious cross-family packages (e.g. .docx containing xl/workbook).
            var foreignPrefixes = extension switch
            {
                ".docx" => new[] { "xl/", "ppt/" },
                ".xlsx" => new[] { "word/", "ppt/" },
                ".pptx" => new[] { "word/", "xl/" },
                _ => Array.Empty<string>(),
            };

            foreach (var foreign in foreignPrefixes)
            {
                if (archive.Entries.Any(entry =>
                        entry.FullName.StartsWith(foreign, StringComparison.OrdinalIgnoreCase)))
                {
                    return false;
                }
            }

            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }
}
