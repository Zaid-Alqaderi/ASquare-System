using System.Buffers;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Xml;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Memory;

namespace A.Square.PublicApi.Modules.Submissions.Application;

public static class UploadedFileInspector
{
    public const int MaxZipEntries = 256;
    public const int MaxZipEntryNameLength = 260;
    public const long MaxInspectedXmlBytes = 1_000_000;
    public const int MaxCompressionRatio = 100;
    public const int MaxFileNameLength = 255;
    public const int MaxImageDimension = 65_535;
    public const long MaxTotalPixels = 25_000_000;
    public const int MaxImageFrames = 1;
    public const int HashBufferBytes = 65_536;

    internal const string PackageRelationshipsNamespace =
        "http://schemas.openxmlformats.org/package/2006/relationships";
    internal const string PackageContentTypesNamespace =
        "http://schemas.openxmlformats.org/package/2006/content-types";
    internal const string OfficeDocumentRelationshipType =
        "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument";

    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] ZipSignature = [0x50, 0x4B, 0x03, 0x04];
    private static readonly byte[] ZipEmptySignature = [0x50, 0x4B, 0x05, 0x06];

    private static readonly Configuration ImageConfiguration = CreateImageConfiguration();

    public static Task<InspectedUpload> InspectCareerCvAsync(
        string localPath,
        string declaredFileName,
        string? declaredContentType,
        CancellationToken cancellationToken)
    {
        return InspectAsync(
            localPath,
            declaredFileName,
            declaredContentType,
            SubmissionLimits.AllowedCvExtensions,
            SubmissionLimits.AllowedCvContentTypes,
            SubmissionLimits.MaxCareerCvBytes,
            allowImages: false,
            cancellationToken);
    }

    public static Task<InspectedUpload> InspectServiceAttachmentAsync(
        string localPath,
        string declaredFileName,
        string? declaredContentType,
        CancellationToken cancellationToken)
    {
        return InspectAsync(
            localPath,
            declaredFileName,
            declaredContentType,
            SubmissionLimits.AllowedServiceAttachmentExtensions,
            SubmissionLimits.AllowedServiceAttachmentContentTypes,
            SubmissionLimits.MaxServiceAttachmentBytes,
            allowImages: true,
            cancellationToken);
    }

    private static async Task<InspectedUpload> InspectAsync(
        string localPath,
        string declaredFileName,
        string? declaredContentType,
        IReadOnlyList<string> allowedExtensions,
        IReadOnlyList<string> allowedContentTypes,
        long maxBytes,
        bool allowImages,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sanitizedName = SanitizeFileName(declaredFileName);
        var extension = Path.GetExtension(sanitizedName).ToLowerInvariant();
        if (!allowedExtensions.Contains(extension, StringComparer.Ordinal))
        {
            throw SubmissionException.FileType();
        }

        var info = new FileInfo(localPath);
        if (!info.Exists || info.Length <= 0)
        {
            throw SubmissionException.FileType();
        }

        if (info.Length > maxBytes)
        {
            throw SubmissionException.FileTooLarge();
        }

        var header = await ReadHeaderAsync(localPath, 16, cancellationToken);
        var detectedType = DetectContentType(extension, header, allowImages);
        if (detectedType is null || !allowedContentTypes.Contains(detectedType, StringComparer.OrdinalIgnoreCase))
        {
            throw SubmissionException.FileType();
        }

        var declared = declaredContentType?.Trim();
        if (string.IsNullOrWhiteSpace(declared)
            || !string.Equals(declared, detectedType, StringComparison.OrdinalIgnoreCase))
        {
            throw SubmissionException.FileType();
        }

        switch (extension)
        {
            case ".docx":
                await ValidateOoxmlAsync(localPath, OoxmlFamily.Word, maxBytes, cancellationToken);
                break;
            case ".pptx":
                await ValidateOoxmlAsync(localPath, OoxmlFamily.Presentation, maxBytes, cancellationToken);
                break;
            case ".xlsx":
                await ValidateOoxmlAsync(localPath, OoxmlFamily.Spreadsheet, maxBytes, cancellationToken);
                break;
            case ".pdf":
                await PdfIntakeEnvelopeValidator.ValidateAsync(localPath, cancellationToken);
                break;
            case ".png":
            case ".jpg":
            case ".jpeg":
                await ValidateImageAsync(localPath, cancellationToken);
                break;
            default:
                throw SubmissionException.FileType();
        }

        return new InspectedUpload
        {
            SanitizedFileName = sanitizedName,
            DetectedContentType = detectedType,
            NormalizedExtension = extension,
            SizeBytes = info.Length,
            Sha256Hex = await HashFileAsync(localPath, cancellationToken),
            LocalPath = localPath,
        };
    }

    public static string SanitizeFileName(string? declaredFileName)
    {
        if (string.IsNullOrWhiteSpace(declaredFileName))
        {
            throw SubmissionException.FileType();
        }

        var name = Path.GetFileName(declaredFileName.Replace('\\', '/').Trim());
        if (string.IsNullOrWhiteSpace(name) || name is "." or "..")
        {
            throw SubmissionException.FileType();
        }

        var builder = new StringBuilder(name.Length);
        foreach (var character in name)
        {
            if (character is ':' or '*' or '?' or '"' or '<' or '>' or '|' or '/' or '\\' || char.IsControl(character))
            {
                continue;
            }

            builder.Append(character);
        }

        var sanitized = builder.ToString().Trim();
        if (sanitized.Length == 0 || sanitized.Length > MaxFileNameLength)
        {
            throw SubmissionException.FileType();
        }

        if (sanitized.Contains("..", StringComparison.Ordinal))
        {
            throw SubmissionException.FileType();
        }

        return sanitized;
    }

    internal static Configuration ImageSharpConfiguration => ImageConfiguration;

    internal static async Task<string> HashFileAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            HashBufferBytes,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        return await HashStreamAsync(stream, cancellationToken);
    }

    internal static async Task<string> HashStreamAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = ArrayPool<byte>.Shared.Rent(HashBufferBytes);
        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var read = await stream.ReadAsync(buffer.AsMemory(0, HashBufferBytes), cancellationToken);
                if (read <= 0)
                {
                    break;
                }

                hasher.AppendData(buffer.AsSpan(0, read));
            }

            return Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static Configuration CreateImageConfiguration()
    {
        var configuration = Configuration.Default.Clone();
        configuration.MemoryAllocator = MemoryAllocator.Create(
            new MemoryAllocatorOptions
            {
                MaximumPoolSizeMegabytes = 32,
                AllocationLimitMegabytes = 128,
            });
        return configuration;
    }

    private static DecoderOptions CreateDecoderOptions() =>
        new()
        {
            Configuration = ImageConfiguration,
            SkipMetadata = true,
            MaxFrames = MaxImageFrames,
        };

    private static async Task<byte[]> ReadHeaderAsync(string path, int length, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            16,
            FileOptions.Asynchronous);
        var buffer = new byte[length];
        var read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
        if (read <= 0)
        {
            throw SubmissionException.FileType();
        }

        if (read < buffer.Length)
        {
            Array.Resize(ref buffer, read);
        }

        return buffer;
    }

    private static string? DetectContentType(string extension, byte[] header, bool allowImages)
    {
        return extension switch
        {
            ".pdf" when StartsWith(header, PdfSignature) => "application/pdf",
            ".docx" when IsZip(header) =>
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".pptx" when IsZip(header) =>
                "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            ".xlsx" when IsZip(header) =>
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".png" when allowImages && StartsWith(header, PngSignature) => "image/png",
            ".jpg" or ".jpeg" when allowImages && StartsWith(header, JpegSignature) => "image/jpeg",
            _ => null,
        };
    }

    private static bool IsZip(byte[] header) =>
        StartsWith(header, ZipSignature) || StartsWith(header, ZipEmptySignature);

    private static bool StartsWith(byte[] header, byte[] prefix)
    {
        if (header.Length < prefix.Length)
        {
            return false;
        }

        for (var index = 0; index < prefix.Length; index++)
        {
            if (header[index] != prefix[index])
            {
                return false;
            }
        }

        return true;
    }

    private static async Task ValidateImageAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var decoderOptions = CreateDecoderOptions();

        await using var identifyStream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        ImageInfo? info;
        try
        {
            info = await Image.IdentifyAsync(decoderOptions, identifyStream, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            throw SubmissionException.FileType();
        }

        if (info is null || info.Width <= 0 || info.Height <= 0)
        {
            throw SubmissionException.FileType();
        }

        if (info.Width > MaxImageDimension || info.Height > MaxImageDimension)
        {
            throw SubmissionException.FileType();
        }

        try
        {
            checked
            {
                var totalPixels = (long)info.Width * info.Height;
                if (totalPixels > MaxTotalPixels)
                {
                    throw SubmissionException.FileType();
                }
            }
        }
        catch (OverflowException)
        {
            throw SubmissionException.FileType();
        }

        cancellationToken.ThrowIfCancellationRequested();

        await using var decodeStream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        try
        {
            using var image = await Image.LoadAsync(decoderOptions, decodeStream, cancellationToken);
            if (image.Width <= 0 || image.Height <= 0 || image.Frames.Count > MaxImageFrames)
            {
                throw SubmissionException.FileType();
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (SubmissionException)
        {
            throw;
        }
        catch (Exception)
        {
            throw SubmissionException.FileType();
        }
    }

    private static async Task ValidateOoxmlAsync(
        string path,
        OoxmlFamily family,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var file = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                64 * 1024,
                FileOptions.Asynchronous);
            using var archive = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
            if (archive.Entries.Count == 0 || archive.Entries.Count > MaxZipEntries)
            {
                throw SubmissionException.FileType();
            }

            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long aggregateUncompressed = 0;
            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var canonicalName = CanonicalizeZipEntryPath(entry.FullName);
                ValidateZipEntry(entry, canonicalName, maxBytes);
                if (!names.Add(canonicalName))
                {
                    throw SubmissionException.FileType();
                }

                aggregateUncompressed += entry.Length;
                if (aggregateUncompressed > maxBytes)
                {
                    throw SubmissionException.FileType();
                }
            }

            if (!names.Contains("[Content_Types].xml") || !names.Contains("_rels/.rels"))
            {
                throw SubmissionException.FileType();
            }

            var contentTypesXml = await ReadXmlEntryAsync(archive, "[Content_Types].xml", cancellationToken);
            RejectMacrosAndEncryption(names, contentTypesXml);
            var mainPart = ResolveExpectedMainPart(family);
            Require(names, mainPart);
            ValidateContentTypesOverride(archive, mainPart, ResolveExpectedMainContentType(family), cancellationToken);
            ValidateRootRelationship(archive, mainPart, cancellationToken);
            await ReadXmlEntryAsync(archive, mainPart, cancellationToken);
        }
        catch (SubmissionException)
        {
            throw;
        }
        catch (InvalidDataException)
        {
            throw SubmissionException.FileType();
        }
        catch (IOException)
        {
            throw SubmissionException.FileType();
        }
        catch (XmlException)
        {
            throw SubmissionException.FileType();
        }
    }

    private static void ValidateZipEntry(ZipArchiveEntry entry, string canonicalName, long maxBytes)
    {
        if (canonicalName.Length > MaxZipEntryNameLength)
        {
            throw SubmissionException.FileType();
        }

        if (entry.Length < 0 || entry.CompressedLength < 0)
        {
            throw SubmissionException.FileType();
        }

        if (entry.Length > maxBytes)
        {
            throw SubmissionException.FileType();
        }

        if (entry.CompressedLength > 0
            && entry.Length / Math.Max(entry.CompressedLength, 1) > MaxCompressionRatio
            && entry.Length > 64_000)
        {
            throw SubmissionException.FileType();
        }
    }

    private static string CanonicalizeZipEntryPath(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw SubmissionException.FileType();
        }

        var normalized = name.Replace('\\', '/');
        if (normalized.Contains('%')
            || normalized.Contains(':')
            || normalized.StartsWith('/')
            || normalized.Contains("//", StringComparison.Ordinal))
        {
            throw SubmissionException.FileType();
        }

        var segments = normalized.Split('/', StringSplitOptions.None);
        if (segments.Length == 0)
        {
            throw SubmissionException.FileType();
        }

        foreach (var segment in segments)
        {
            if (segment.Length == 0 || segment is "." or "..")
            {
                throw SubmissionException.FileType();
            }
        }

        return string.Join('/', segments);
    }

    private static async Task<string> ReadXmlEntryAsync(
        ZipArchive archive,
        string name,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var document = LoadBoundedXml(archive, name, cancellationToken);
        await Task.CompletedTask;
        return document.OuterXml;
    }

    private static XmlDocument LoadBoundedXml(
        ZipArchive archive,
        string name,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entry = FindZipEntry(archive, name) ?? throw SubmissionException.FileType();
        if (entry.Length > MaxInspectedXmlBytes)
        {
            throw SubmissionException.FileType();
        }

        using var stream = entry.Open();
        using var limited = new LimitedReadStream(stream, MaxInspectedXmlBytes);
        using var reader = CreateSecureXmlReader(limited);
        var document = new XmlDocument { XmlResolver = null };
        document.Load(reader);
        if (document.DocumentElement is null)
        {
            throw SubmissionException.FileType();
        }

        // Consume the complete document: Load already did. Reject leftover trailing content
        // by requiring the reader to be exhausted.
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        return document;
    }

    private static ZipArchiveEntry? FindZipEntry(ZipArchive archive, string canonicalName)
    {
        foreach (var entry in archive.Entries)
        {
            if (string.Equals(
                    CanonicalizeZipEntryPath(entry.FullName),
                    canonicalName,
                    StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    private static XmlReader CreateSecureXmlReader(Stream stream)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
        };
        return XmlReader.Create(stream, settings);
    }

    private static void RejectMacrosAndEncryption(HashSet<string> names, string contentTypes)
    {
        foreach (var name in names)
        {
            var lower = name.ToLowerInvariant();
            if (lower.Contains("vbaproject", StringComparison.Ordinal)
                || lower.Contains("vbadata", StringComparison.Ordinal)
                || lower.Contains("encryptedpackage", StringComparison.Ordinal)
                || lower.EndsWith(".bin", StringComparison.Ordinal) && lower.Contains("vba", StringComparison.Ordinal))
            {
                throw SubmissionException.FileType();
            }
        }

        if (contentTypes.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase)
            || contentTypes.Contains("vnd.ms-office.vbaProject", StringComparison.OrdinalIgnoreCase)
            || contentTypes.Contains("encrypted", StringComparison.OrdinalIgnoreCase))
        {
            throw SubmissionException.FileType();
        }
    }

    private static string ResolveExpectedMainPart(OoxmlFamily family) =>
        family switch
        {
            OoxmlFamily.Word => "word/document.xml",
            OoxmlFamily.Presentation => "ppt/presentation.xml",
            OoxmlFamily.Spreadsheet => "xl/workbook.xml",
            _ => throw SubmissionException.FileType(),
        };

    private static string ResolveExpectedMainContentType(OoxmlFamily family) =>
        family switch
        {
            OoxmlFamily.Word =>
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml",
            OoxmlFamily.Presentation =>
                "application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml",
            OoxmlFamily.Spreadsheet =>
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml",
            _ => throw SubmissionException.FileType(),
        };

    private static void ValidateContentTypesOverride(
        ZipArchive archive,
        string expectedMainPart,
        string expectedContentType,
        CancellationToken cancellationToken)
    {
        var document = LoadBoundedXml(archive, "[Content_Types].xml", cancellationToken);
        var root = document.DocumentElement!;
        if (!string.Equals(root.NamespaceURI, PackageContentTypesNamespace, StringComparison.Ordinal)
            || !string.Equals(root.LocalName, "Types", StringComparison.Ordinal))
        {
            throw SubmissionException.FileType();
        }

        var manager = new XmlNamespaceManager(document.NameTable);
        manager.AddNamespace("ct", PackageContentTypesNamespace);
        var overrides = root.SelectNodes("ct:Override", manager);
        if (overrides is null)
        {
            throw SubmissionException.FileType();
        }

        var matched = 0;
        foreach (XmlNode node in overrides)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!string.Equals(node.NamespaceURI, PackageContentTypesNamespace, StringComparison.Ordinal))
            {
                throw SubmissionException.FileType();
            }

            var partName = node.Attributes?["PartName"]?.Value;
            var contentType = node.Attributes?["ContentType"]?.Value;
            if (partName is null || contentType is null)
            {
                continue;
            }

            string canonicalPart;
            try
            {
                canonicalPart = CanonicalizeZipEntryPath(partName.TrimStart('/'));
            }
            catch (SubmissionException)
            {
                throw SubmissionException.FileType();
            }

            if (!string.Equals(canonicalPart, expectedMainPart, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!string.Equals(contentType, expectedContentType, StringComparison.OrdinalIgnoreCase))
            {
                throw SubmissionException.FileType();
            }

            matched++;
            if (matched > 1)
            {
                throw SubmissionException.FileType();
            }
        }

        if (matched != 1)
        {
            throw SubmissionException.FileType();
        }
    }

    private static void ValidateRootRelationship(
        ZipArchive archive,
        string expectedMainPart,
        CancellationToken cancellationToken)
    {
        var document = LoadBoundedXml(archive, "_rels/.rels", cancellationToken);
        var root = document.DocumentElement!;
        if (!string.Equals(root.NamespaceURI, PackageRelationshipsNamespace, StringComparison.Ordinal)
            || !string.Equals(root.LocalName, "Relationships", StringComparison.Ordinal))
        {
            throw SubmissionException.FileType();
        }

        var manager = new XmlNamespaceManager(document.NameTable);
        manager.AddNamespace("rel", PackageRelationshipsNamespace);
        var relationships = root.SelectNodes("rel:Relationship", manager);
        if (relationships is null)
        {
            throw SubmissionException.FileType();
        }

        var matched = 0;
        foreach (XmlNode node in relationships)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!string.Equals(node.NamespaceURI, PackageRelationshipsNamespace, StringComparison.Ordinal))
            {
                throw SubmissionException.FileType();
            }

            var type = node.Attributes?["Type"]?.Value;
            var target = node.Attributes?["Target"]?.Value;
            var targetMode = node.Attributes?["TargetMode"]?.Value;
            if (!string.Equals(type, OfficeDocumentRelationshipType, StringComparison.Ordinal))
            {
                continue;
            }

            if (targetMode is not null
                && !string.Equals(targetMode, "Internal", StringComparison.OrdinalIgnoreCase))
            {
                throw SubmissionException.FileType();
            }

            if (string.IsNullOrWhiteSpace(target))
            {
                throw SubmissionException.FileType();
            }

            string canonicalTarget;
            try
            {
                canonicalTarget = CanonicalizeZipEntryPath(target.TrimStart('/'));
            }
            catch (SubmissionException)
            {
                throw SubmissionException.FileType();
            }

            if (!string.Equals(canonicalTarget, expectedMainPart, StringComparison.OrdinalIgnoreCase))
            {
                throw SubmissionException.FileType();
            }

            matched++;
            if (matched > 1)
            {
                throw SubmissionException.FileType();
            }
        }

        if (matched != 1)
        {
            throw SubmissionException.FileType();
        }
    }

    private static void Require(HashSet<string> names, string part)
    {
        if (!names.Contains(part))
        {
            throw SubmissionException.FileType();
        }
    }

    private enum OoxmlFamily
    {
        Word,
        Presentation,
        Spreadsheet,
    }

    private sealed class LimitedReadStream(Stream inner, long maxBytes) : Stream
    {
        private long _remaining = maxBytes;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_remaining <= 0)
            {
                throw SubmissionException.FileType();
            }

            var toRead = (int)Math.Min(count, _remaining);
            var read = inner.Read(buffer, offset, toRead);
            _remaining -= read;
            return read;
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_remaining <= 0)
            {
                throw SubmissionException.FileType();
            }

            var toRead = (int)Math.Min(count, _remaining);
            var read = await inner.ReadAsync(buffer.AsMemory(offset, toRead), cancellationToken);
            _remaining -= read;
            return read;
        }

        public override void Flush() => inner.Flush();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
