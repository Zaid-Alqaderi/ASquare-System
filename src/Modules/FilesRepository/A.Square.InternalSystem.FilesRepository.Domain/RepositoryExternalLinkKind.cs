namespace A.Square.InternalSystem.FilesRepository.Domain;

/// <summary>The kind of content an external link points to (D-049). Legacy rows default to <see cref="Drive"/>.</summary>
public enum RepositoryExternalLinkKind
{
    /// <summary>A Google Drive / Dropbox / other external drive folder or file.</summary>
    Drive,

    /// <summary>An external video URL (YouTube, Vimeo, etc.).</summary>
    Video,

    /// <summary>A Reels-style short-form video link (Instagram Reels, TikTok, etc.).</summary>
    Reel,

    /// <summary>Any other ordinary URL.</summary>
    Other,
}
