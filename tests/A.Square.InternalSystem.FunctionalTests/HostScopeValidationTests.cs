using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class HostScopeValidationTests(InternalSystemWebApplicationFactory factory)
{
    /// <summary>
    /// Regression for B1: conventional middleware is created once, so a scoped service (the
    /// DbContext behind ICurrentEmployeeContextResolver) taken in its constructor is captured for the
    /// app's lifetime and shared by every request. Scope validation turns that into a startup failure.
    /// </summary>
    [Fact]
    public async Task Host_pipeline_has_no_scoped_service_captured_by_singleton_middleware()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var validating = factory.WithWebHostBuilder(builder =>
            builder.UseDefaultServiceProvider(options => options.ValidateScopes = true));

        using var client = validating.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live", cancellationToken)).StatusCode);
    }
}
