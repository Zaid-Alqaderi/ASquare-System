using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;

namespace A.Square.PublicApi.Modules.Submissions.Api;

internal sealed class ParsedFilePart
{
    public required string FieldName { get; init; }

    public required string FileName { get; init; }

    public required string? DeclaredContentType { get; init; }

    public required string LocalPath { get; init; }
}

internal sealed class ParsedSubmissionBody
{
    public required IReadOnlyDictionary<string, string> Scalars { get; init; }

    public required IReadOnlyList<ParsedFilePart> Files { get; init; }
}

internal static class SubmissionMultipartParser
{
    public static bool TryValidateEnvelope(
        HttpRequest request,
        ISubmissionTransportSettings transport,
        out string boundary)
    {
        boundary = string.Empty;
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var mediaType)
            || !string.Equals(mediaType.MediaType.Value, "multipart/form-data", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var rawBoundary = HeaderUtilities.RemoveQuotes(mediaType.Boundary).Value;
        if (string.IsNullOrWhiteSpace(rawBoundary)
            || rawBoundary.Length > transport.MaxBoundaryLength)
        {
            return false;
        }

        boundary = rawBoundary;
        return true;
    }

    public static async Task<ParsedSubmissionBody> ReadAsync(
        HttpRequest request,
        string boundary,
        ISubmissionTempSpool spool,
        ISubmissionTransportSettings transport,
        IReadOnlySet<string> allowedScalars,
        IReadOnlySet<string> allowedFiles,
        bool allowRepeatedFiles,
        long maxTotalFileBytes,
        CancellationToken cancellationToken)
    {
        // Keep MultipartReader's per-section cap strictly above application byte counters so
        // overflow is reported as FileTooLarge (413), not InvalidDataException→Validation (400).
        var reader = new MultipartReader(boundary, request.Body)
        {
            HeadersCountLimit = transport.MaxHeaderCount,
            BodyLengthLimit = checked(Math.Max(maxTotalFileBytes, transport.MaxScalarFieldBytes) + 1),
        };

        var scalars = new Dictionary<string, string>(StringComparer.Ordinal);
        var files = new List<ParsedFilePart>();
        var partCount = 0;
        long totalFileBytes = 0;

        try
        {
            while (await reader.ReadNextSectionAsync(cancellationToken) is { } section)
            {
                partCount++;
                if (partCount > transport.MaxFieldCount)
                {
                    throw SubmissionException.Validation("The request contains too many fields.");
                }

                if (section.Headers is null || section.Headers.Count > transport.MaxHeaderCount)
                {
                    throw SubmissionException.Validation("The request is malformed.");
                }

                if (!ContentDispositionHeaderValue.TryParse(
                        section.ContentDisposition,
                        out var disposition)
                    || !disposition.DispositionType.Equals("form-data")
                    || string.IsNullOrWhiteSpace(disposition.Name.Value))
                {
                    throw SubmissionException.Validation("The request is malformed.");
                }

                var fieldName = disposition.Name.Value;
                if (SubmissionFieldNames.ForbiddenFields.Contains(fieldName))
                {
                    throw SubmissionException.Validation("The request contains an unsupported field.");
                }

                var hasFileName = !string.IsNullOrWhiteSpace(disposition.FileName.Value)
                    || !string.IsNullOrWhiteSpace(disposition.FileNameStar.Value);

                if (hasFileName)
                {
                    if (!allowedFiles.Contains(fieldName))
                    {
                        throw SubmissionException.Validation("The request contains an unsupported field.");
                    }

                    if (!allowRepeatedFiles && files.Any(file => file.FieldName == fieldName))
                    {
                        throw SubmissionException.Validation("The request contains a duplicate field.");
                    }

                    await using var handle = await spool.CreateWritableFileAsync(cancellationToken);
                    var copied = await CopyBoundedAsync(
                        section.Body,
                        handle.Stream,
                        maxTotalFileBytes - totalFileBytes,
                        cancellationToken);
                    await handle.DisposeAsync();
                    if (copied <= 0)
                    {
                        throw SubmissionException.FileType();
                    }

                    totalFileBytes += copied;
                    if (totalFileBytes > maxTotalFileBytes)
                    {
                        throw SubmissionException.FileTooLarge();
                    }

                    var fileName = disposition.FileNameStar.HasValue
                        ? disposition.FileNameStar.Value
                        : disposition.FileName.Value;
                    if (string.IsNullOrWhiteSpace(fileName))
                    {
                        throw SubmissionException.Validation("The request is malformed.");
                    }

                    files.Add(
                        new ParsedFilePart
                        {
                            FieldName = fieldName,
                            FileName = fileName,
                            DeclaredContentType = section.ContentType,
                            LocalPath = handle.Path,
                        });
                }
                else
                {
                    if (!allowedScalars.Contains(fieldName))
                    {
                        throw SubmissionException.Validation("The request contains an unsupported field.");
                    }

                    if (scalars.ContainsKey(fieldName))
                    {
                        throw SubmissionException.Validation("The request contains a duplicate field.");
                    }

                    var value = await ReadScalarAsync(section.Body, transport.MaxScalarFieldBytes, cancellationToken);
                    scalars[fieldName] = value;
                }
            }
        }
        catch (InvalidDataException)
        {
            throw SubmissionException.Validation("The request is malformed.");
        }

        return new ParsedSubmissionBody
        {
            Scalars = scalars,
            Files = files,
        };
    }

    private static async Task<string> ReadScalarAsync(
        Stream stream,
        int maxBytes,
        CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream(maxBytes);
        var buffer = new byte[1024];
        var total = 0;
        while (true)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > maxBytes)
            {
                throw SubmissionException.Validation("A field exceeds the allowed size.");
            }

            await memory.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        return System.Text.Encoding.UTF8.GetString(memory.ToArray());
    }

    private static async Task<long> CopyBoundedAsync(
        Stream source,
        Stream destination,
        long remaining,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[64 * 1024];
        long total = 0;
        while (true)
        {
            var read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > remaining)
            {
                throw SubmissionException.FileTooLarge();
            }

            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }

        return total;
    }
}
