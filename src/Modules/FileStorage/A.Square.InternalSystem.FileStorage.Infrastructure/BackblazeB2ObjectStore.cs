using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using A.Square.InternalSystem.FileStorage.Application;
using Microsoft.Extensions.Logging;

namespace A.Square.InternalSystem.FileStorage.Infrastructure;

/// <summary>
/// Backblaze B2 object store, reached through B2's S3-compatible API. Every object lives in a single B2
/// bucket; <c>containerName</c>/<c>blobKey</c> become the leading segments of the object key, so no file
/// content is ever written to local disk by this store.
/// </summary>
public sealed class BackblazeB2ObjectStore : IFileObjectStore
{
    private readonly IAmazonS3 _s3;
    private readonly string _bucketName;
    private readonly ILogger<BackblazeB2ObjectStore> _logger;

    public BackblazeB2ObjectStore(
        IAmazonS3 s3Client,
        string bucketName,
        string containerName,
        ILogger<BackblazeB2ObjectStore> logger)
    {
        ArgumentNullException.ThrowIfNull(s3Client);
        ArgumentNullException.ThrowIfNull(logger);
        if (string.IsNullOrWhiteSpace(bucketName))
        {
            throw new ArgumentException("A bucket name is required.", nameof(bucketName));
        }

        _s3 = s3Client;
        _bucketName = bucketName;
        _logger = logger;
        ContainerName = containerName;
    }

    public string ContainerName { get; }

    public async Task UploadAsync(
        string containerName,
        string blobKey,
        Stream content,
        string contentType,
        long sizeBytes,
        string sha256Hash,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var key = BuildObjectKey(containerName, blobKey);

        var request = new PutObjectRequest
        {
            BucketName = _bucketName,
            Key = key,
            InputStream = content,
            ContentType = contentType,
            AutoCloseStream = false,
        };
        request.Metadata.Add("sha256", sha256Hash);

        try
        {
            await _s3.PutObjectAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is AmazonServiceException or HttpRequestException)
        {
            throw new FileStorageUnavailableException("Backblaze B2 upload failed.", exception);
        }
    }

    public async Task<bool> ExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken)
    {
        var key = BuildObjectKey(containerName, blobKey);
        try
        {
            await _s3.GetObjectMetadataAsync(
                new GetObjectMetadataRequest { BucketName = _bucketName, Key = key },
                cancellationToken);
            return true;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is AmazonServiceException or HttpRequestException)
        {
            throw new FileStorageUnavailableException("Backblaze B2 existence check failed.", exception);
        }
    }

    public async Task<Stream> OpenReadAsync(string containerName, string blobKey, CancellationToken cancellationToken)
    {
        var key = BuildObjectKey(containerName, blobKey);
        try
        {
            var response = await _s3.GetObjectAsync(
                new GetObjectRequest { BucketName = _bucketName, Key = key },
                cancellationToken);
            return response.ResponseStream;
        }
        catch (AmazonS3Exception exception) when (exception.StatusCode == HttpStatusCode.NotFound)
        {
            throw new FileStorageNotFoundException();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is AmazonServiceException or HttpRequestException)
        {
            throw new FileStorageUnavailableException("Backblaze B2 download failed.", exception);
        }
    }

    public async Task DeleteIfExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken)
    {
        var key = BuildObjectKey(containerName, blobKey);
        try
        {
            // S3-compatible DeleteObject is already idempotent: deleting a key that does not exist
            // returns success rather than a 404, matching the "if exists" contract without extra checks.
            await _s3.DeleteObjectAsync(
                new DeleteObjectRequest { BucketName = _bucketName, Key = key },
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is AmazonServiceException or HttpRequestException)
        {
            // Best-effort cleanup, matching the previous local-disk store: a delete failure must never
            // surface as an upload/registration failure to the caller.
            _logger.LogWarning(
                exception,
                "Backblaze B2 delete failed for {ContainerName}/{BlobKey}.",
                containerName,
                blobKey);
        }
    }

    private static string BuildObjectKey(string containerName, string blobKey)
    {
        if (string.IsNullOrWhiteSpace(containerName))
        {
            throw new ArgumentException("A container name is required.", nameof(containerName));
        }

        if (string.IsNullOrWhiteSpace(blobKey) ||
            blobKey.Contains("..", StringComparison.Ordinal) ||
            Path.IsPathRooted(blobKey) ||
            blobKey.Contains(':', StringComparison.Ordinal))
        {
            throw new ArgumentException("Blob key is invalid.", nameof(blobKey));
        }

        return $"{containerName}/{blobKey.Replace('\\', '/')}";
    }
}
