namespace A.Square.InternalSystem.FileStorage.Application;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    /// <summary>
    /// Default container (object-key prefix / B2 "folder") for Files Repository objects. Provider-independent:
    /// used as the leading path segment of the object key. Other modules pass their own container names
    /// (<c>chat</c>, <c>avatars</c>, submissions, …) into <see cref="IFileObjectStore"/> explicitly.
    /// </summary>
    public string ContainerName { get; set; } = "internal-files";

    public FileScannerOptions Scanner { get; set; } = new();

    /// <summary>
    /// Credentials and bucket information for the Backblaze B2 object store, consumed through B2's
    /// S3-compatible API. This is the only <c>IFileObjectStore</c> implementation registered for the
    /// application; there is no local-disk fallback. Profile avatars, Files Repository, Reports, Chat
    /// attachments and Website Submissions all use this store.
    /// </summary>
    public BackblazeB2Options BackblazeB2 { get; set; } = new();
}

/// <summary>Configuration under <c>FileStorage:BackblazeB2</c>. All values are required; never hardcode them.</summary>
public sealed class BackblazeB2Options
{
    /// <summary>The B2 application key ID (not the master account ID) — the S3 "access key".</summary>
    public string? KeyId { get; set; }

    /// <summary>The B2 application key secret — the S3 "secret key". Never log or commit this value.</summary>
    public string? ApplicationKey { get; set; }

    /// <summary>The B2 bucket name that holds every stored object for this application.</summary>
    public string? BucketName { get; set; }

    /// <summary>
    /// The B2 S3-compatible endpoint host for the bucket's region, e.g. <c>s3.us-west-002.backblazeb2.com</c>
    /// (no scheme). Found on the bucket's detail page in the B2 dashboard ("Endpoint").
    /// </summary>
    public string? Endpoint { get; set; }

    /// <summary>The B2 region segment of the endpoint, e.g. <c>us-west-002</c>. Required for SigV4 signing.</summary>
    public string? Region { get; set; }
}

/// <summary>Configuration under <c>FileStorage:Scanner</c>.</summary>
public sealed class FileScannerOptions
{
    public const string ClamAvProvider = "ClamAv";

    public const string DevelopmentProvider = "Development";

    /// <summary><c>ClamAv</c> (clamd over TCP) or <c>Development</c> (Development/Testing only).</summary>
    public string? Provider { get; set; }

    public string? Host { get; set; }

    public int Port { get; set; } = 3310;

    public int TimeoutSeconds { get; set; } = 30;
}
