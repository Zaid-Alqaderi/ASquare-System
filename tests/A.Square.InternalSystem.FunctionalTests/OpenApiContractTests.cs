using System.Net;
using System.Text.Json;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class OpenApiContractTests(InternalSystemWebApplicationFactory factory)
{
    // CI and local type generation set this to receive the served document (see frontend "api:types").
    private const string OutputPathVariable = "OPENAPI_OUTPUT_PATH";

    [Fact]
    public async Task OpenApi_document_is_served_and_describes_the_api()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var document = await ReadDocumentAsync(cancellationToken);

        Assert.StartsWith("3.", document.RootElement.GetProperty("openapi").GetString(), StringComparison.Ordinal);
        Assert.True(document.RootElement.GetProperty("paths").EnumerateObject().Any());
    }

    [Fact]
    public async Task OpenApi_document_describes_enums_as_strings()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var document = await ReadDocumentAsync(cancellationToken);

        var enumSchemas = document.RootElement.GetProperty("components").GetProperty("schemas")
            .EnumerateObject()
            .Where(schema => schema.Value.TryGetProperty("enum", out _))
            .ToList();

        Assert.NotEmpty(enumSchemas);
        foreach (var schema in enumSchemas)
        {
            Assert.True(
                schema.Value.GetProperty("enum").EnumerateArray().All(value => value.ValueKind == JsonValueKind.String),
                $"Enum schema '{schema.Name}' must list string values, not numbers.");
        }
    }

    private async Task<JsonDocument> ReadDocumentAsync(CancellationToken cancellationToken)
    {
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/openapi/v1.json", cancellationToken)).StatusCode);

        // The document stays behind the deny-by-default fallback policy; any verified identity may read it.
        using var client = factory.WithVerifiedIdentity("test-provider", "test-tenant", Guid.NewGuid().ToString("N")).CreateClient();
        var response = await client.GetAsync("/openapi/v1.json", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync(cancellationToken);

        var outputPath = Environment.GetEnvironmentVariable(OutputPathVariable);
        if (!string.IsNullOrWhiteSpace(outputPath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
            await File.WriteAllTextAsync(outputPath, json, cancellationToken);
        }

        return JsonDocument.Parse(json);
    }
}
