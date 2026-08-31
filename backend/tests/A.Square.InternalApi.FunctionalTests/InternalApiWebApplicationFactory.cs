using A.Square.InternalApi.Host;
using A.Square.InternalApi.Modules.ContentGovernance.Application;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace A.Square.InternalApi.FunctionalTests;

public sealed class InternalApiWebApplicationFactory : WebApplicationFactory<InternalApiAssemblyMarker>
{
    private const string UnusedConnectionString =
        "Host=127.0.0.1;Port=1;Database=internal_functional_isolation;Username=x;Password=y;Timeout=1;Command Timeout=1;Pooling=false";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:PublicWebsite", UnusedConnectionString);
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:PublicWebsite"] = UnusedConnectionString,
            }));

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IContentMutationReadiness>();
            services.AddSingleton<IContentMutationReadiness, ReadyContentMutationReadiness>();
            services.RemoveAll<IContentManagementService>();
            services.AddSingleton<IContentManagementService, FakeContentManagementService>();
            services.AddSingleton<IInternalAuthenticationAdapter, TestInternalAuthenticationAdapter>();
            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestInternalAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = TestInternalAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, TestInternalAuthenticationHandler>(
                    TestInternalAuthenticationHandler.SchemeName,
                    _ => { });
            services.AddControllers().AddApplicationPart(typeof(Wp1ProbeController).Assembly);
            services.PostConfigure<HealthCheckServiceOptions>(options =>
            {
                foreach (var registration in options.Registrations
                             .Where(registration => registration.Tags.Contains("ready"))
                             .ToArray())
                {
                    options.Registrations.Remove(registration);
                }
            });
        });
    }
}

internal sealed class ReadyContentMutationReadiness : IContentMutationReadiness
{
    public ValueTask<bool> IsReadyAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(true);
}

internal sealed class FakeContentManagementService : IContentManagementService
{
    private static readonly Guid RootId = Guid.Parse("60000000-0000-0000-0000-000000000001");
    private static readonly SiteContentDto Site = new(RootId, 0, false, null, null);
    private static readonly DepartmentContentDto Department = new(
        RootId,
        "it-solutions",
        "it",
        0,
        false,
        null,
        null);
    private static readonly ContentCatalogDto Catalog = new(
        RootId,
        ContentCatalogKind.Departments,
        0,
        false,
        null,
        null);

    public Task<ContentOperationResult<SiteContentDto>> GetSiteAsync(CancellationToken cancellationToken) =>
        Success(Site);

    public Task<ContentOperationResult<ContentHistoryPageDto>> GetSiteHistoryAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken) =>
        Success(new ContentHistoryPageDto([], page, pageSize, 0));

    public Task<ContentOperationResult<SiteContentDto>> SaveSiteDraftAsync(
        SaveSiteDraftCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken) => Success(Site);

    public Task<ContentOperationResult<SiteContentDto>> RestoreSiteDraftAsync(
        RestoreContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken) => Success(Site);

    public Task<ContentOperationResult<SiteContentDto>> PublishSiteAsync(
        PublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken) => Success(Site);

    public Task<ContentOperationResult<SiteContentDto>> UnpublishSiteAsync(
        UnpublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken) => Success(Site);

    public Task<ContentOperationResult<DepartmentContentDto>> GetDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken) => Success(Department);

    public Task<ContentOperationResult<DepartmentContentDto>> SaveDepartmentDraftAsync(
        Guid departmentId,
        SaveDepartmentDraftCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken) => Success(Department);

    public Task<ContentOperationResult<DepartmentContentDto>> RestoreDepartmentDraftAsync(
        Guid departmentId,
        RestoreContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken) => Success(Department);

    public Task<ContentOperationResult<DepartmentContentDto>> PublishDepartmentAsync(
        Guid departmentId,
        PublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken) => Success(Department);

    public Task<ContentOperationResult<DepartmentContentDto>> UnpublishDepartmentAsync(
        Guid departmentId,
        UnpublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken) => Success(Department);

    public Task<ContentOperationResult<ContentCatalogDto>> GetCatalogAsync(
        ContentCatalogKind kind,
        CancellationToken cancellationToken) => Success(Catalog with { Kind = kind });

    public Task<ContentOperationResult<ContentCatalogDto>> SaveCatalogDraftAsync(
        ContentCatalogKind kind,
        SaveCatalogDraftCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken) => Success(Catalog with { Kind = kind });

    public Task<ContentOperationResult<ContentCatalogDto>> PublishCatalogAsync(
        ContentCatalogKind kind,
        PublishContentCommand command,
        ContentActorContext actor,
        CancellationToken cancellationToken) => Success(Catalog with { Kind = kind });

    private static Task<ContentOperationResult<T>> Success<T>(T value) =>
        Task.FromResult(ContentOperationResult<T>.Success(value));
}
