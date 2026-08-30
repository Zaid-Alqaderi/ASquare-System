using Microsoft.Extensions.Hosting;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal static class BlobProviderConfiguration
{
    public static bool IsConfigured(SubmissionsOptions options, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);

        var blob = options.Blob;
        if (!string.Equals(blob.ContainerName, AzureQuarantineBlobStorage.ContainerName, StringComparison.Ordinal))
        {
            return false;
        }

        if (environment.IsProduction())
        {
            if (blob.UseDevelopmentEmulator)
            {
                return false;
            }

            if (!Uri.TryCreate(blob.ServiceUri, UriKind.Absolute, out var serviceUri))
            {
                return false;
            }

            try
            {
                AzureQuarantineBlobStorage.ValidateProductionBlobEndpoint(serviceUri, blob.AccountName);
            }
            catch (InvalidOperationException)
            {
                return false;
            }

            return true;
        }

        if (blob.UseDevelopmentEmulator)
        {
            return true;
        }

        if (!Uri.TryCreate(blob.ServiceUri, UriKind.Absolute, out var developmentAzureUri))
        {
            return false;
        }

        try
        {
            AzureQuarantineBlobStorage.ValidateProductionBlobEndpoint(developmentAzureUri, blob.AccountName);
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        return true;
    }

    public static string Identity(SubmissionsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var blob = options.Blob;
        return string.Join(
            '|',
            blob.UseDevelopmentEmulator ? "emulator" : "azure",
            blob.AccountName?.Trim() ?? string.Empty,
            blob.ServiceUri?.Trim() ?? string.Empty,
            blob.ContainerName ?? string.Empty);
    }
}
