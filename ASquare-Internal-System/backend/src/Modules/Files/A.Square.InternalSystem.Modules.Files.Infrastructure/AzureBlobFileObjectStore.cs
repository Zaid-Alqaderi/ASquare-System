using Azure;
using Azure.Identity;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using A.Square.InternalSystem.Modules.Files.Application;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Modules.Files.Infrastructure;

public sealed class AzureBlobFileObjectStore : IFileObjectStore
{
    private readonly BlobServiceClient _serviceClient;
    private readonly FileStorageOptions _options;
    private readonly ILogger<AzureBlobFileObjectStore> _logger;

    public AzureBlobFileObjectStore(
        BlobServiceClient serviceClient,
        IOptions<FileStorageOptions> options,
        ILogger<AzureBlobFileObjectStore> logger)
    {
        _serviceClient = serviceClient ?? throw new ArgumentNullException(nameof(serviceClient));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        ValidateContainerName(_options.ContainerName);
        ContainerName = _options.ContainerName;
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
        ArgumentException.ThrowIfNullOrWhiteSpace(blobKey);
        ArgumentNullException.ThrowIfNull(content);
        try
        {
            var blob = GetContainer(containerName).GetBlobClient(blobKey);
            await blob.UploadAsync(
                content,
                new BlobUploadOptions
                {
                    HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
                    Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["sha256"] = sha256Hash,
                        ["size"] = sizeBytes.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    },
                    Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All },
                },
                cancellationToken);
        }
        catch (RequestFailedException exception)
        {
            _logger.LogError(exception, "Internal file object upload failed.");
            throw new FileDependencyUnavailableException("The file storage provider is unavailable.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Internal file object upload failed.");
            throw new FileDependencyUnavailableException("The file storage provider is unavailable.");
        }
    }

    public async Task<bool> ExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken)
    {
        try
        {
            return await GetContainer(containerName).GetBlobClient(blobKey).ExistsAsync(cancellationToken: cancellationToken);
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            return false;
        }
        catch (RequestFailedException exception)
        {
            _logger.LogError(exception, "Internal file object existence check failed.");
            throw new FileDependencyUnavailableException("The file storage provider is unavailable.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Internal file object existence check failed.");
            throw new FileDependencyUnavailableException("The file storage provider is unavailable.");
        }
    }

    public async Task<Stream> OpenReadAsync(string containerName, string blobKey, CancellationToken cancellationToken)
    {
        try
        {
            var response = await GetContainer(containerName).GetBlobClient(blobKey).DownloadStreamingAsync(cancellationToken: cancellationToken);
            return response.Value.Content;
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
            throw new RepositoryFileNotFoundException();
        }
        catch (RequestFailedException exception)
        {
            _logger.LogError(exception, "Internal file object download failed.");
            throw new FileDependencyUnavailableException("The file storage provider is unavailable.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Internal file object download failed.");
            throw new FileDependencyUnavailableException("The file storage provider is unavailable.");
        }
    }

    public async Task DeleteIfExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken)
    {
        try
        {
            await GetContainer(containerName).GetBlobClient(blobKey).DeleteIfExistsAsync(cancellationToken: cancellationToken);
        }
        catch (RequestFailedException exception) when (exception.Status == 404)
        {
        }
        catch (RequestFailedException exception)
        {
            _logger.LogError(exception, "Internal file object compensation delete failed.");
            throw new FileDependencyUnavailableException("The file storage provider is unavailable.");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Internal file object compensation delete failed.");
            throw new FileDependencyUnavailableException("The file storage provider is unavailable.");
        }
    }

    public static BlobServiceClient CreateClient(FileStorageOptions options, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);
        ValidateContainerName(options.ContainerName);

        if (options.UseDevelopmentEmulator)
        {
            if (!environment.IsDevelopment())
            {
                throw new InvalidOperationException("The development Blob emulator can only be used in Development.");
            }

            return new BlobServiceClient("UseDevelopmentStorage=true", CreateClientOptions(options));
        }

        if (!Uri.TryCreate(options.ServiceUri, UriKind.Absolute, out var serviceUri)
            || serviceUri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(serviceUri.UserInfo)
            || !string.IsNullOrEmpty(serviceUri.Query)
            || !string.IsNullOrEmpty(serviceUri.Fragment)
            || (serviceUri.AbsolutePath is not ("" or "/")))
        {
            throw new InvalidOperationException("A private HTTPS Blob service URI is required.");
        }

        if (environment.IsProduction() && string.IsNullOrWhiteSpace(options.AccountName))
        {
            throw new InvalidOperationException("A production Blob account name is required.");
        }

        if (environment.IsProduction())
        {
            var host = serviceUri.Host.ToLowerInvariant();
            var suffix = ".blob.core.windows.net";
            if (!host.EndsWith(suffix, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The production Blob URI must use an Azure Blob endpoint.");
            }

            var accountFromHost = host[..^suffix.Length];
            if (!string.Equals(accountFromHost, options.AccountName, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("The Blob account name does not match the service URI host.");
            }
        }

        return new BlobServiceClient(serviceUri, new DefaultAzureCredential(), CreateClientOptions(options));
    }

    private BlobContainerClient GetContainer(string containerName)
    {
        ValidateContainerName(containerName);
        return _serviceClient.GetBlobContainerClient(containerName);
    }

    private static BlobClientOptions CreateClientOptions(FileStorageOptions options)
    {
        var clientOptions = new BlobClientOptions();
        clientOptions.Retry.NetworkTimeout = TimeSpan.FromSeconds(Math.Max(1, options.TimeoutSeconds));
        clientOptions.Retry.MaxRetries = 3;
        return clientOptions;
    }

    private static void ValidateContainerName(string containerName)
    {
        if (string.IsNullOrWhiteSpace(containerName)
            || containerName.Length is < 3 or > 63
            || containerName.Any(character => !(char.IsLower(character) || char.IsDigit(character) || character == '-'))
            || containerName.StartsWith('-')
            || containerName.EndsWith('-')
            || containerName.Contains("--", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The Blob container name is invalid.");
        }
    }
}
