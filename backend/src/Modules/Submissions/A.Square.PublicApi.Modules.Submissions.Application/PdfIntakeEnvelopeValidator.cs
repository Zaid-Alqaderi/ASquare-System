using System.Buffers;

namespace A.Square.PublicApi.Modules.Submissions.Application;

/// <summary>
/// Minimal bounded PDF intake envelope checks for WP13 (D-19).
/// Does not parse xref, trailers, catalogs, page trees, encryption, or content safety.
/// Acceptance into PendingScan is not a Clean or structural-safety claim.
/// </summary>
internal static class PdfIntakeEnvelopeValidator
{
    public const int MaxTailBytes = 65_536;

    private static readonly byte[] HeaderPrefix = "%PDF-"u8.ToArray();
    private static readonly byte[] EofMarker = "%%EOF"u8.ToArray();

    public static async Task ValidateAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        await ValidateAsync(stream, cancellationToken);
    }

    internal static async Task ValidateAsync(Stream stream, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(stream);
        cancellationToken.ThrowIfCancellationRequested();

        if (!stream.CanSeek || stream.Length <= 0 || stream.Length > SubmissionLimits.MaxServiceAttachmentBytes)
        {
            throw SubmissionException.FileType();
        }

        await ValidateHeaderAsync(stream, cancellationToken);
        await ValidateTerminalEofAsync(stream, cancellationToken);
    }

    private static async Task ValidateHeaderAsync(Stream stream, CancellationToken cancellationToken)
    {
        stream.Seek(0, SeekOrigin.Begin);
        var needed = HeaderPrefix.Length + 3 + 2; // "%PDF-" + "1.0"/"2.0" + up to CRLF
        var buffer = ArrayPool<byte>.Shared.Rent(needed);
        try
        {
            var read = await stream.ReadAsync(buffer.AsMemory(0, needed), cancellationToken);
            if (read < HeaderPrefix.Length + 3 + 1)
            {
                throw SubmissionException.FileType();
            }

            // Reject UTF-8 BOM prefix.
            if (read >= 3 && buffer[0] == 0xEF && buffer[1] == 0xBB && buffer[2] == 0xBF)
            {
                throw SubmissionException.FileType();
            }

            if (!buffer.AsSpan(0, HeaderPrefix.Length).SequenceEqual(HeaderPrefix))
            {
                throw SubmissionException.FileType();
            }

            var major = buffer[5];
            if (buffer[6] != (byte)'.')
            {
                throw SubmissionException.FileType();
            }

            var minor = buffer[7];
            var versionOk = (major == (byte)'1' && minor is >= (byte)'0' and <= (byte)'7')
                || (major == (byte)'2' && minor == (byte)'0');
            if (!versionOk)
            {
                throw SubmissionException.FileType();
            }

            // Header must be followed by LF or CRLF; bare CR is rejected.
            var afterVersion = 8;
            if (afterVersion >= read)
            {
                throw SubmissionException.FileType();
            }

            if (buffer[afterVersion] == (byte)'\n')
            {
                return;
            }

            if (buffer[afterVersion] == (byte)'\r')
            {
                if (afterVersion + 1 >= read || buffer[afterVersion + 1] != (byte)'\n')
                {
                    throw SubmissionException.FileType();
                }

                return;
            }

            throw SubmissionException.FileType();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static async Task ValidateTerminalEofAsync(Stream stream, CancellationToken cancellationToken)
    {
        var length = stream.Length;
        var window = (int)Math.Min(length, MaxTailBytes);
        var start = length - window;
        stream.Seek(start, SeekOrigin.Begin);

        var buffer = ArrayPool<byte>.Shared.Rent(window);
        try
        {
            var offset = 0;
            while (offset < window)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var read = await stream.ReadAsync(buffer.AsMemory(offset, window - offset), cancellationToken);
                if (read <= 0)
                {
                    break;
                }

                offset += read;
            }

            if (offset != window)
            {
                throw SubmissionException.FileType();
            }

            var lastEof = LastIndexOf(buffer.AsSpan(0, window), EofMarker);
            if (lastEof < 0)
            {
                throw SubmissionException.FileType();
            }

            var after = lastEof + EofMarker.Length;
            while (after < window)
            {
                if (!IsPermittedTrailingWhitespace(buffer[after]))
                {
                    throw SubmissionException.FileType();
                }

                after++;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static int LastIndexOf(ReadOnlySpan<byte> haystack, ReadOnlySpan<byte> needle)
    {
        for (var index = haystack.Length - needle.Length; index >= 0; index--)
        {
            if (haystack[index..].StartsWith(needle))
            {
                return index;
            }
        }

        return -1;
    }

    private static bool IsPermittedTrailingWhitespace(byte value) =>
        value is 0x00 or 0x09 or 0x0A or 0x0C or 0x0D or 0x20;
}
