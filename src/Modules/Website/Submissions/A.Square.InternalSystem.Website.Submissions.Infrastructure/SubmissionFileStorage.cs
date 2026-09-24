namespace A.Square.InternalSystem.Website.Submissions.Infrastructure;

/// <summary>
/// Where Submissions keeps intake files inside the shared <c>IFileObjectStore</c>. The relative
/// <c>storage_key</c> columns on <c>cv_files</c> and <c>service_request_attachments</c> are keys within
/// <see cref="Container"/> (D-034: these tables keep their own metadata until after launch).
/// </summary>
internal static class SubmissionFileStorage
{
    public const string Container = "submissions";

    /// <summary>Builds a collision-free object key, keeping only a plain alphanumeric extension.</summary>
    public static string NewBlobKey(string directory, string fileName)
    {
        var extension = Path.GetExtension(Path.GetFileName(fileName)).TrimStart('.');
        var safeExtension = extension.Length is > 0 and <= 10 && extension.All(char.IsAsciiLetterOrDigit)
            ? $".{extension.ToLowerInvariant()}"
            : string.Empty;
        return $"{directory}/{Guid.NewGuid():N}{safeExtension}";
    }
}
