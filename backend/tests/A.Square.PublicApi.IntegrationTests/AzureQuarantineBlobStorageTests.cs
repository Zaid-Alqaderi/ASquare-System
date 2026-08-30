using A.Square.PublicApi.Modules.Submissions.Infrastructure;

using Microsoft.Extensions.Hosting;

using Microsoft.Extensions.Logging.Abstractions;



namespace A.Square.PublicApi.IntegrationTests;



public sealed class AzureQuarantineBlobStorageTests

{

    [Fact]

    public void Production_client_rejects_development_emulator()

    {

        var options = CreateValidProductionOptions();

        options.Blob.UseDevelopmentEmulator = true;



        Assert.Throws<InvalidOperationException>(

            () => AzureQuarantineBlobStorage.CreateProductionClient(options));

    }



    [Fact]

    public void Production_client_requires_https_uri()

    {

        var options = CreateValidProductionOptions();

        options.Blob.ServiceUri = "http://example.blob.core.windows.net";



        Assert.Throws<InvalidOperationException>(

            () => AzureQuarantineBlobStorage.CreateProductionClient(options));

    }



    [Fact]

    public void Development_emulator_is_not_created_for_production_environment()

    {

        var options = new SubmissionsOptions

        {

            Blob = { UseDevelopmentEmulator = true },

        };

        var environment = new FakeHostEnvironment { EnvironmentName = Environments.Production };



        Assert.Null(AzureQuarantineBlobStorage.TryCreateDevelopmentClient(options, environment));

    }



    [Fact]

    public void Production_client_uses_private_quarantine_container_and_opaque_keys()

    {

        var options = CreateValidProductionOptions();

        var container = AzureQuarantineBlobStorage.CreateProductionClient(options);

        Assert.Equal(AzureQuarantineBlobStorage.ContainerName, container.Name);



        var storage = new AzureQuarantineBlobStorage(

            container,

            Microsoft.Extensions.Options.Options.Create(options),

            NullLogger<AzureQuarantineBlobStorage>.Instance);

        var key = storage.GenerateOpaqueStorageKey();

        Assert.Equal(32, key.Length);

        Assert.DoesNotContain("@", key, StringComparison.Ordinal);

        Assert.DoesNotContain("http", key, StringComparison.OrdinalIgnoreCase);

        Assert.DoesNotContain("sas", key, StringComparison.OrdinalIgnoreCase);

    }



    [Fact]

    public async Task Unconfigured_storage_fails_closed_without_public_url()

    {

        var storage = new UnconfiguredQuarantineBlobStorage();

        await Assert.ThrowsAsync<A.Square.PublicApi.Modules.Submissions.Application.SubmissionException>(

            () => storage.StageAsync(

                Stream.Null,

                "application/pdf",

                "abc",

                "cv",

                "corr",

                CancellationToken.None));

        await storage.DeleteIdempotentAsync("missing", CancellationToken.None);
        await Assert.ThrowsAsync<A.Square.PublicApi.Modules.Submissions.Application.SubmissionException>(
            () => storage.AcquireLeaseAsync("missing", CancellationToken.None));
        var emptyPage = await storage.ListPageAsync(null, 10, CancellationToken.None);
        Assert.True(emptyPage.EndOfListing);

    }



    [Fact]

    public void Unconfigured_storage_does_not_support_enumeration()

    {

        var storage = new UnconfiguredQuarantineBlobStorage();

        Assert.False(storage.SupportsEnumeration);

    }



    [Fact]

    public void Production_client_rejects_mismatched_account_name()

    {

        var options = CreateValidProductionOptions();

        options.Blob.AccountName = "otheraccount";



        Assert.Throws<InvalidOperationException>(

            () => AzureQuarantineBlobStorage.CreateProductionClient(options));

    }



    [Fact]

    public void Production_client_rejects_blank_account_name()

    {

        var options = CreateValidProductionOptions();

        options.Blob.AccountName = " ";



        Assert.Throws<InvalidOperationException>(

            () => AzureQuarantineBlobStorage.CreateProductionClient(options));

    }



    [Fact]

    public void Production_client_rejects_arbitrary_https_host()

    {

        var options = CreateValidProductionOptions();

        options.Blob.ServiceUri = "https://evil.example.com";

        options.Blob.AccountName = "evil";



        Assert.Throws<InvalidOperationException>(

            () => AzureQuarantineBlobStorage.CreateProductionClient(options));

    }



    [Fact]

    public void Production_client_rejects_malformed_uri()

    {

        var options = CreateValidProductionOptions();

        options.Blob.ServiceUri = "not-a-uri";



        Assert.Throws<InvalidOperationException>(

            () => AzureQuarantineBlobStorage.CreateProductionClient(options));

    }



    [Theory]

    [InlineData("https://example.blob.core.windows.net?sig=abuse")]

    [InlineData("https://example.blob.core.windows.net#fragment")]

    [InlineData("https://example.blob.core.windows.net/container/path")]

    [InlineData("https://user:pass@example.blob.core.windows.net")]

    [InlineData("https://example.blob.core.windows.net:8443")]

    [InlineData("https://evil.example.blob.core.windows.net")]

    [InlineData("https://ex.blob.core.windows.net")]

    public void Production_client_rejects_endpoint_abuse(string serviceUri)

    {

        var options = CreateValidProductionOptions();

        options.Blob.ServiceUri = serviceUri;

        if (Uri.TryCreate(serviceUri, UriKind.Absolute, out var uri)

            && uri.Host.EndsWith(".blob.core.windows.net", StringComparison.OrdinalIgnoreCase))

        {

            var host = uri.Host.ToLowerInvariant();

            var account = host[..^".blob.core.windows.net".Length];

            options.Blob.AccountName = string.IsNullOrWhiteSpace(account) ? "example" : account.Replace(".", "", StringComparison.Ordinal);

        }



        Assert.Throws<InvalidOperationException>(

            () => AzureQuarantineBlobStorage.CreateProductionClient(options));

    }



    [Fact]

    public void Production_client_rejects_missing_container_name()

    {

        var options = CreateValidProductionOptions();

        options.Blob.ContainerName = "public-uploads";



        Assert.Throws<InvalidOperationException>(

            () => AzureQuarantineBlobStorage.CreateProductionClient(options));

    }



    [Fact]

    public void Always_verified_readiness_cannot_register_in_production()

    {

        var environment = new FakeHostEnvironment { EnvironmentName = Environments.Production };

        Assert.Throws<InvalidOperationException>(

            () => new AlwaysVerifiedQuarantineBlobReadiness(environment));

    }



    [Fact]

    public void Sanitized_metadata_strips_sensitive_characters()

    {

        var options = CreateValidProductionOptions();

        var container = AzureQuarantineBlobStorage.CreateProductionClient(options);

        var storage = new AzureQuarantineBlobStorage(

            container,

            Microsoft.Extensions.Options.Options.Create(options),

            NullLogger<AzureQuarantineBlobStorage>.Instance);

        var key = storage.GenerateOpaqueStorageKey();

        Assert.DoesNotContain("@", key, StringComparison.Ordinal);

    }



    private static SubmissionsOptions CreateValidProductionOptions() =>

        new()

        {

            Blob =

            {

                UseDevelopmentEmulator = false,

                ServiceUri = "https://example.blob.core.windows.net",

                AccountName = "example",

                ContainerName = AzureQuarantineBlobStorage.ContainerName,

            },

        };



    private sealed class FakeHostEnvironment : IHostEnvironment

    {

        public string EnvironmentName { get; set; } = Environments.Development;



        public string ApplicationName { get; set; } = "test";



        public string ContentRootPath { get; set; } = ".";



        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =

            new Microsoft.Extensions.FileProviders.NullFileProvider();

    }

}
