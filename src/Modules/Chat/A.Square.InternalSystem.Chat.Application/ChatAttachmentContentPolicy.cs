using System.Text;

namespace A.Square.InternalSystem.Chat.Application;

public static class ChatAttachmentContentPolicy
{
    public const string BinaryContentType = "application/octet-stream";

    private static readonly byte[] CompoundDocumentSignature = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] ZipLocalFileSignature = [0x50, 0x4B, 0x03, 0x04];
    private static readonly byte[] ZipEmptyArchiveSignature = [0x50, 0x4B, 0x05, 0x06];
    private static readonly byte[] ZipSpannedArchiveSignature = [0x50, 0x4B, 0x07, 0x08];

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        BinaryContentType,
        "application/pdf",
        "application/zip",
        "application/msword",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        "image/png",
        "image/jpeg",
        "image/gif",
        "image/webp",
        "text/plain",
        "text/csv",
    };

    public static string? NormalizeAllowedContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType)
            || contentType.Length > 128
            || contentType.Any(char.IsControl))
        {
            return null;
        }

        var mediaType = contentType.Trim().ToLowerInvariant().Split(';', 2)[0].Trim();
        return AllowedContentTypes.Contains(mediaType) ? mediaType : null;
    }

    public static bool MatchesContent(string contentType, ReadOnlySpan<byte> sample)
    {
        if (sample.IsEmpty || LooksLikeActiveText(sample))
        {
            return false;
        }

        return contentType switch
        {
            BinaryContentType => true,
            "application/pdf" => sample.StartsWith("%PDF-"u8),
            "application/zip"
                or "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
                or "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
                or "application/vnd.openxmlformats-officedocument.presentationml.presentation" =>
                IsZip(sample),
            "application/msword" => sample.StartsWith(CompoundDocumentSignature),
            "image/png" => sample.StartsWith(PngSignature),
            "image/jpeg" => sample.StartsWith(JpegSignature),
            "image/gif" => sample.StartsWith("GIF87a"u8) || sample.StartsWith("GIF89a"u8),
            "image/webp" => sample.Length >= 12
                && sample.StartsWith("RIFF"u8)
                && sample[8..].StartsWith("WEBP"u8),
            "text/plain" or "text/csv" => IsUtf8Text(sample),
            _ => false,
        };
    }

    private static bool IsZip(ReadOnlySpan<byte> sample) =>
        sample.StartsWith(ZipLocalFileSignature)
        || sample.StartsWith(ZipEmptyArchiveSignature)
        || sample.StartsWith(ZipSpannedArchiveSignature);

    private static bool IsUtf8Text(ReadOnlySpan<byte> sample)
    {
        if (sample.Contains((byte)0))
        {
            return false;
        }

        try
        {
            _ = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true)
                .GetString(sample);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }

    private static bool LooksLikeActiveText(ReadOnlySpan<byte> sample)
    {
        var length = Math.Min(sample.Length, 512);
        if (!IsUtf8Text(sample[..length]))
        {
            return false;
        }

        var text = Encoding.UTF8.GetString(sample[..length])
            .TrimStart('\uFEFF', ' ', '\t', '\r', '\n')
            .ToLowerInvariant();
        return text.StartsWith("<!doctype html", StringComparison.Ordinal)
            || text.StartsWith("<html", StringComparison.Ordinal)
            || text.StartsWith("<svg", StringComparison.Ordinal)
            || text.StartsWith("<script", StringComparison.Ordinal)
            || (text.StartsWith("<?xml", StringComparison.Ordinal)
                && text.Contains("<svg", StringComparison.Ordinal));
    }
}
