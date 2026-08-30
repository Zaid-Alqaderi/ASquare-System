namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class InspectedUpload
{
    public required string SanitizedFileName { get; init; }

    public required string DetectedContentType { get; init; }

    public required string NormalizedExtension { get; init; }

    public required long SizeBytes { get; init; }

    public required string Sha256Hex { get; init; }

    public required string LocalPath { get; init; }
}
