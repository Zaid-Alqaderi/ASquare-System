using System.Net;

namespace A.Square.PublicApi.FunctionalTests;

public sealed class InternalContentRouteBoundaryTests(IsolatedWebApplicationFactory factory) :
    IClassFixture<IsolatedWebApplicationFactory>
{
    [Theory]
    [InlineData("/api/v1/content/site")]
    [InlineData("/api/v1/content/departments/10000000-0000-0000-0000-000000000001")]
    [InlineData("/api/v1/content/catalogs/departments")]
    public async Task Public_host_does_not_register_internal_content_routes(string path)
    {
        using var response = await factory.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
