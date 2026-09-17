using A.Square.InternalSystem.Careers.Application;
using A.Square.InternalSystem.ContentGovernance.Application;
using A.Square.InternalSystem.Departments.Application;

namespace A.Square.InternalSystem.WebsiteIntegration;

internal static class WebsiteManagementMapping
{
    public static WebsiteApiActor Actor(
        Guid tenantId,
        Guid objectId,
        string? subject,
        string name,
        string? correlationId,
        string? role,
        IReadOnlyCollection<Guid>? departments,
        bool committee = false) =>
        new(tenantId, objectId, subject, name, correlationId, role, departments, committee);

    public static ContentOperationResult<T> Content<T>(WebsiteApiResponse<T> response) =>
        response.Outcome switch
        {
            WebsiteApiOutcome.Success when response.Value is not null => ContentOperationResult<T>.Success(response.Value),
            WebsiteApiOutcome.NotFound => ContentOperationResult<T>.Failure(ContentOperationError.NotFound, response.ErrorCode ?? "ASQ-WEBSITE-NOT-FOUND"),
            WebsiteApiOutcome.Conflict => ContentOperationResult<T>.Failure(ContentOperationError.Conflict, response.ErrorCode ?? "ASQ-WEBSITE-CONFLICT"),
            WebsiteApiOutcome.Validation => ContentOperationResult<T>.Failure(ContentOperationError.Validation, response.ErrorCode ?? "ASQ-WEBSITE-VALIDATION"),
            WebsiteApiOutcome.Forbidden => ContentOperationResult<T>.Failure(ContentOperationError.Forbidden, response.ErrorCode ?? "ASQ-WEBSITE-FORBIDDEN"),
            _ => ContentOperationResult<T>.Failure(ContentOperationError.DependencyUnavailable, response.ErrorCode ?? "ASQ-WEBSITE-CONTENT-MANAGEMENT-UNAVAILABLE"),
        };

    public static CareerOpportunityOperationResult<T> Career<T>(WebsiteApiResponse<T> response) =>
        response.Outcome switch
        {
            WebsiteApiOutcome.Success when response.Value is not null => CareerOpportunityOperationResult<T>.Success(response.Value),
            WebsiteApiOutcome.NotFound => CareerOpportunityOperationResult<T>.Failure(CareerOpportunityOperationError.NotFound, response.ErrorCode ?? "ASQ-WEBSITE-NOT-FOUND"),
            WebsiteApiOutcome.Conflict => CareerOpportunityOperationResult<T>.Failure(CareerOpportunityOperationError.Conflict, response.ErrorCode ?? "ASQ-WEBSITE-CONFLICT"),
            WebsiteApiOutcome.Validation => CareerOpportunityOperationResult<T>.Failure(CareerOpportunityOperationError.Validation, response.ErrorCode ?? "ASQ-WEBSITE-VALIDATION"),
            WebsiteApiOutcome.Forbidden => CareerOpportunityOperationResult<T>.Failure(CareerOpportunityOperationError.Forbidden, response.ErrorCode ?? "ASQ-WEBSITE-FORBIDDEN"),
            _ => CareerOpportunityOperationResult<T>.Failure(CareerOpportunityOperationError.DependencyUnavailable, response.ErrorCode ?? "ASQ-WEBSITE-CAREERS-MANAGEMENT-UNAVAILABLE"),
        };

    public static ServiceOperationResult<T> Service<T>(WebsiteApiResponse<T> response) =>
        response.Outcome switch
        {
            WebsiteApiOutcome.Success when response.Value is not null => ServiceOperationResult<T>.Success(response.Value),
            WebsiteApiOutcome.NotFound => ServiceOperationResult<T>.Failure(ServiceOperationError.NotFound, response.ErrorCode ?? "ASQ-WEBSITE-NOT-FOUND"),
            WebsiteApiOutcome.Conflict => ServiceOperationResult<T>.Failure(ServiceOperationError.Conflict, response.ErrorCode ?? "ASQ-WEBSITE-CONFLICT"),
            WebsiteApiOutcome.Validation => ServiceOperationResult<T>.Failure(ServiceOperationError.Validation, response.ErrorCode ?? "ASQ-WEBSITE-VALIDATION"),
            WebsiteApiOutcome.Forbidden => ServiceOperationResult<T>.Failure(ServiceOperationError.Forbidden, response.ErrorCode ?? "ASQ-WEBSITE-FORBIDDEN"),
            _ => ServiceOperationResult<T>.Failure(ServiceOperationError.DependencyUnavailable, response.ErrorCode ?? "ASQ-WEBSITE-SERVICES-MANAGEMENT-UNAVAILABLE"),
        };
}

internal sealed class WebsiteContentManagementService(WebsiteApiTransport transport) : IContentManagementService
{
    public async Task<ContentOperationResult<SiteContentDto>> GetSiteAsync(ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.GetAsync<SiteContentDto>("/api/internal-integration/v1/content/site", ToActor(actor), cancellationToken));

    public async Task<ContentOperationResult<ContentHistoryPageDto>> GetSiteHistoryAsync(int page, int pageSize, ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.GetAsync<ContentHistoryPageDto>($"/api/internal-integration/v1/content/site/history?page={page}&pageSize={pageSize}", ToActor(actor), cancellationToken));

    public async Task<ContentOperationResult<SiteContentDto>> SaveSiteDraftAsync(SaveSiteDraftCommand command, ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.SendAsync<SiteContentDto>(HttpMethod.Post, "/api/internal-integration/v1/content/site/drafts", new
        {
            command.ExpectedVersion,
            Content = new
            {
                command.Name,
                command.Tagline,
                command.Definition,
                command.Story,
                command.Vision,
                command.HomeHeroHeadline,
                command.HomeHeroBody,
                command.HomeBlocks,
                command.Values,
            },
        }, ToActor(actor), cancellationToken));

    public async Task<ContentOperationResult<SiteContentDto>> RestoreSiteDraftAsync(RestoreContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.SendAsync<SiteContentDto>(HttpMethod.Post, "/api/internal-integration/v1/content/site/restores", command, ToActor(actor), cancellationToken));

    public async Task<ContentOperationResult<SiteContentDto>> PublishSiteAsync(PublishContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.SendAsync<SiteContentDto>(HttpMethod.Post, "/api/internal-integration/v1/content/site/publish", command, ToActor(actor), cancellationToken));

    public async Task<ContentOperationResult<SiteContentDto>> UnpublishSiteAsync(UnpublishContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.SendAsync<SiteContentDto>(HttpMethod.Post, "/api/internal-integration/v1/content/site/unpublish", command, ToActor(actor), cancellationToken));

    public async Task<ContentOperationResult<DepartmentContentDto>> GetDepartmentAsync(Guid departmentId, ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.GetAsync<DepartmentContentDto>($"/api/internal-integration/v1/content/departments/{departmentId:D}", ToActor(actor), cancellationToken));

    public async Task<ContentOperationResult<DepartmentContentDto>> SaveDepartmentDraftAsync(Guid departmentId, SaveDepartmentDraftCommand command, ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.SendAsync<DepartmentContentDto>(HttpMethod.Post, $"/api/internal-integration/v1/content/departments/{departmentId:D}/drafts", new
        {
            command.ExpectedVersion,
            Content = new
            {
                command.Name,
                command.Summary,
                command.Description,
                command.Tagline,
                command.ShortDescription,
                command.ListingTitle,
                command.ListingBody,
                command.LeadershipParagraph,
                command.Features,
            },
        }, ToActor(actor), cancellationToken));

    public async Task<ContentOperationResult<DepartmentContentDto>> RestoreDepartmentDraftAsync(Guid departmentId, RestoreContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.SendAsync<DepartmentContentDto>(HttpMethod.Post, $"/api/internal-integration/v1/content/departments/{departmentId:D}/restores", command, ToActor(actor), cancellationToken));

    public async Task<ContentOperationResult<DepartmentContentDto>> PublishDepartmentAsync(Guid departmentId, PublishContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.SendAsync<DepartmentContentDto>(HttpMethod.Post, $"/api/internal-integration/v1/content/departments/{departmentId:D}/publish", command, ToActor(actor), cancellationToken));

    public async Task<ContentOperationResult<DepartmentContentDto>> UnpublishDepartmentAsync(Guid departmentId, UnpublishContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.SendAsync<DepartmentContentDto>(HttpMethod.Post, $"/api/internal-integration/v1/content/departments/{departmentId:D}/unpublish", command, ToActor(actor), cancellationToken));

    public async Task<ContentOperationResult<ContentCatalogDto>> GetCatalogAsync(ContentCatalogKind kind, ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.GetAsync<ContentCatalogDto>($"/api/internal-integration/v1/content/catalogs/{CatalogName(kind)}", ToActor(actor), cancellationToken));

    public async Task<ContentOperationResult<ContentCatalogDto>> SaveCatalogDraftAsync(ContentCatalogKind kind, SaveCatalogDraftCommand command, ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.SendAsync<ContentCatalogDto>(HttpMethod.Post, $"/api/internal-integration/v1/content/catalogs/{CatalogName(kind)}/drafts", command, ToActor(actor), cancellationToken));

    public async Task<ContentOperationResult<ContentCatalogDto>> PublishCatalogAsync(ContentCatalogKind kind, PublishContentCommand command, ContentActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Content(await transport.SendAsync<ContentCatalogDto>(HttpMethod.Post, $"/api/internal-integration/v1/content/catalogs/{CatalogName(kind)}/publish", command, ToActor(actor), cancellationToken));

    private static WebsiteApiActor ToActor(ContentActorContext actor) => WebsiteManagementMapping.Actor(actor.TenantId, actor.ObjectId, actor.ObjectId.ToString("D"), actor.DisplayName ?? "Internal user", actor.CorrelationId.ToString("D"), actor.BusinessRole, actor.DepartmentIds, actor.IsAdministrationCommitteeMember);
    private static string CatalogName(ContentCatalogKind kind) => kind switch { ContentCatalogKind.Departments => "departments", ContentCatalogKind.Contacts => "contacts", _ => throw new ArgumentOutOfRangeException(nameof(kind)) };
}

internal sealed class WebsiteCareerOpportunityManagementService(WebsiteApiTransport transport) : ICareerOpportunityManagementService
{
    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityPageDto>> ListAsync(int page, int pageSize, Guid? departmentId, CareerOpportunityActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Career(await transport.GetAsync<InternalCareerOpportunityPageDto>($"/api/internal-integration/v1/career-opportunities?page={page}&pageSize={pageSize}{(departmentId.HasValue ? $"&departmentId={departmentId:D}" : string.Empty)}", ToActor(actor), cancellationToken));

    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> GetAsync(Guid opportunityId, CareerOpportunityActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Career(await transport.GetAsync<InternalCareerOpportunityDetailDto>($"/api/internal-integration/v1/career-opportunities/{opportunityId:D}", ToActor(actor), cancellationToken));

    public async Task<CareerOpportunityOperationResult<IReadOnlyList<InternalCareerOpportunityAuditDto>>> HistoryAsync(Guid opportunityId, CareerOpportunityActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Career(await transport.GetAsync<IReadOnlyList<InternalCareerOpportunityAuditDto>>($"/api/internal-integration/v1/career-opportunities/{opportunityId:D}/history", ToActor(actor), cancellationToken));

    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> CreateAsync(CreateCareerOpportunityCommand command, CareerOpportunityActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Career(await transport.SendAsync<InternalCareerOpportunityDetailDto>(HttpMethod.Post, "/api/internal-integration/v1/career-opportunities", command, ToActor(actor), cancellationToken));

    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> UpdateAsync(Guid opportunityId, UpdateCareerOpportunityCommand command, CareerOpportunityActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Career(await transport.SendAsync<InternalCareerOpportunityDetailDto>(HttpMethod.Put, $"/api/internal-integration/v1/career-opportunities/{opportunityId:D}", command, ToActor(actor), cancellationToken));

    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> OpenAsync(Guid opportunityId, OpenCareerOpportunityCommand command, CareerOpportunityActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Career(await transport.SendAsync<InternalCareerOpportunityDetailDto>(HttpMethod.Post, $"/api/internal-integration/v1/career-opportunities/{opportunityId:D}/open", command, ToActor(actor), cancellationToken));

    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> CloseAsync(Guid opportunityId, CloseCareerOpportunityCommand command, CareerOpportunityActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Career(await transport.SendAsync<InternalCareerOpportunityDetailDto>(HttpMethod.Post, $"/api/internal-integration/v1/career-opportunities/{opportunityId:D}/close", command, ToActor(actor), cancellationToken));

    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> ArchiveAsync(Guid opportunityId, ArchiveCareerOpportunityCommand command, CareerOpportunityActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Career(await transport.SendAsync<InternalCareerOpportunityDetailDto>(HttpMethod.Post, $"/api/internal-integration/v1/career-opportunities/{opportunityId:D}/archive", command, ToActor(actor), cancellationToken));

    private static WebsiteApiActor ToActor(CareerOpportunityActorContext actor) => WebsiteManagementMapping.Actor(actor.TenantId, actor.ObjectId, actor.Subject, actor.Name, actor.CorrelationId, actor.BusinessRole, actor.DepartmentIds);
}

internal sealed class WebsiteServiceManagementService(WebsiteApiTransport transport) : IServiceManagementService
{
    public async Task<ServiceOperationResult<InternalServiceCatalogDto>> GetCatalogAsync(Guid departmentId, ServiceActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Service(await transport.GetAsync<InternalServiceCatalogDto>($"/api/internal-integration/v1/departments/{departmentId:D}/service-catalog", ToActor(actor), cancellationToken));

    public async Task<ServiceOperationResult<InternalServiceCatalogDto>> SaveCatalogDraftAsync(Guid departmentId, SaveServiceCatalogDraftCommand command, ServiceActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Service(await transport.SendAsync<InternalServiceCatalogDto>(HttpMethod.Put, $"/api/internal-integration/v1/departments/{departmentId:D}/service-catalog/draft", command, ToActor(actor), cancellationToken));

    public async Task<ServiceOperationResult<InternalServiceCatalogDto>> PublishCatalogAsync(Guid departmentId, PublishServiceCatalogCommand command, ServiceActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Service(await transport.SendAsync<InternalServiceCatalogDto>(HttpMethod.Post, $"/api/internal-integration/v1/departments/{departmentId:D}/service-catalog/publish", command, ToActor(actor), cancellationToken));

    public async Task<ServiceOperationResult<IReadOnlyList<InternalServiceListItemDto>>> ListByDepartmentAsync(Guid departmentId, ServiceActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Service(await transport.GetAsync<IReadOnlyList<InternalServiceListItemDto>>($"/api/internal-integration/v1/departments/{departmentId:D}/services", ToActor(actor), cancellationToken));

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> GetAsync(Guid serviceId, ServiceActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Service(await transport.GetAsync<InternalServiceDetailDto>($"/api/internal-integration/v1/departments/services/{serviceId:D}", ToActor(actor), cancellationToken));

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> CreateRootAsync(CreateServiceRootCommand command, ServiceActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Service(await transport.SendAsync<InternalServiceDetailDto>(HttpMethod.Post, $"/api/internal-integration/v1/departments/{command.DepartmentId:D}/services", command, ToActor(actor), cancellationToken));

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> SaveDraftAsync(Guid serviceId, SaveServiceDraftCommand command, ServiceActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Service(await transport.SendAsync<InternalServiceDetailDto>(HttpMethod.Put, $"/api/internal-integration/v1/departments/services/{serviceId:D}/draft", command, ToActor(actor), cancellationToken));

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> PublishAsync(Guid serviceId, PublishServiceCommand command, ServiceActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Service(await transport.SendAsync<InternalServiceDetailDto>(HttpMethod.Post, $"/api/internal-integration/v1/departments/services/{serviceId:D}/publish", command, ToActor(actor), cancellationToken));

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> UnpublishAsync(Guid serviceId, UnpublishServiceCommand command, ServiceActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Service(await transport.SendAsync<InternalServiceDetailDto>(HttpMethod.Post, $"/api/internal-integration/v1/departments/services/{serviceId:D}/unpublish", command, ToActor(actor), cancellationToken));

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> ArchiveAsync(Guid serviceId, ArchiveServiceCommand command, ServiceActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Service(await transport.SendAsync<InternalServiceDetailDto>(HttpMethod.Post, $"/api/internal-integration/v1/departments/services/{serviceId:D}/archive", command, ToActor(actor), cancellationToken));

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> RestoreDraftAsync(Guid serviceId, RestoreServiceCommand command, ServiceActorContext actor, CancellationToken cancellationToken) =>
        WebsiteManagementMapping.Service(await transport.SendAsync<InternalServiceDetailDto>(HttpMethod.Post, $"/api/internal-integration/v1/departments/services/{serviceId:D}/restore", command, ToActor(actor), cancellationToken));

    private static WebsiteApiActor ToActor(ServiceActorContext actor) => WebsiteManagementMapping.Actor(actor.TenantId, actor.ObjectId, actor.ObjectId.ToString("D"), "Internal user", actor.CorrelationId.ToString("D"), actor.BusinessRole, actor.DepartmentIds);
}
