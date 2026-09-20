namespace A.Square.InternalSystem.FilesRepository.Application;

public static class FilesRepositoryUploadPolicy
{
    public const long MaxFileSizeBytes = 104_857_600;

    /// <summary>
    /// Allowance for multipart boundaries/headers so a valid 100 MiB file part is not rejected by the envelope limit.
    /// </summary>
    public const long MultipartEnvelopeAllowanceBytes = 1_048_576;

    public const long MaxMultipartRequestBodyBytes = MaxFileSizeBytes + MultipartEnvelopeAllowanceBytes;
    public const int MaxOriginalFileNameLength = 255;
    public const int MaxDisplayNameLength = 255;
    public const int MaxDescriptionLength = 4_000;

    public static readonly IReadOnlyDictionary<string, string> ExtensionContentTypes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = "application/pdf",
            [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            [".txt"] = "text/plain",
            [".csv"] = "text/csv",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png",
            [".webp"] = "image/webp",
        };
}
