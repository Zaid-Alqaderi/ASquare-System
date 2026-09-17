namespace A.Square.InternalSystem.WebsiteIntegration;

public sealed record WebsiteSiteProfileDto(
    string Name,
    string Tagline,
    string Definition,
    string Story,
    string? Vision,
    string? HomeHeroHeadline,
    string? HomeHeroBody,
    IReadOnlyList<WebsiteSiteValueDto> Values,
    IReadOnlyList<WebsiteSiteHomeBlockDto> HomeBlocks,
    IReadOnlyList<WebsiteSiteContactChannelDto> ContactChannels);

public sealed record WebsiteSiteValueDto(string Title, string Description, int DisplayOrder);

public sealed record WebsiteSiteHomeBlockDto(string Kind, string Title, string Description, int DisplayOrder);

public sealed record WebsiteSiteContactChannelDto(string Kind, string Label, string Value, int DisplayOrder);

public sealed record WebsiteDepartmentListItemDto(
    string PublicRouteKey,
    string Slug,
    string Name,
    string Summary,
    int DisplayOrder);

public sealed record WebsiteDepartmentDetailDto(
    string PublicRouteKey,
    string Slug,
    string Name,
    string Summary,
    string Description,
    string Tagline,
    string? ShortDescription,
    string? ListingTitle,
    string? ListingBody,
    string? LeadershipParagraph,
    int DisplayOrder,
    IReadOnlyList<WebsiteDepartmentFeatureDto> Features,
    IReadOnlyList<WebsiteDepartmentServiceDto> Services);

public sealed record WebsiteDepartmentFeatureDto(string Title, string? Description, int DisplayOrder);

public sealed record WebsiteDepartmentServiceDto(string Slug, string Title, string Description, int DisplayOrder);

public sealed record WebsiteServiceListItemDto(
    string Slug,
    string Title,
    string Description,
    string DepartmentSlug,
    string DepartmentName);

public sealed record WebsiteCareerOpportunityPageDto(
    IReadOnlyList<WebsiteCareerOpportunityListItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record WebsiteCareerOpportunityListItemDto(
    string Title,
    string Slug,
    string Summary,
    string EngagementType,
    DateTimeOffset? Deadline,
    string DepartmentSlug,
    string DepartmentName);

public sealed record WebsiteCareerOpportunityDetailDto(
    string Title,
    string Slug,
    string Summary,
    string Description,
    string EngagementType,
    DateTimeOffset? Deadline,
    string DepartmentSlug,
    string DepartmentName,
    IReadOnlyList<string> Skills);

public sealed record WebsitePortfolioPageDto(
    IReadOnlyList<WebsitePortfolioListItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record WebsitePortfolioListItemDto(
    string Title,
    string Summary,
    string Details,
    string? ExternalUrl,
    DateOnly? CompletedOn,
    bool IsFeatured,
    string DepartmentSlug,
    string DepartmentName);

public sealed record WebsiteSubmissionSettingsDto(
    string PrivacyPolicyVersion,
    WebsiteCareerApplicationSettingsDto CareerApplications,
    WebsiteServiceRequestSettingsDto ServiceRequests);

public sealed record WebsiteCareerApplicationSettingsDto(
    bool Enabled,
    IReadOnlyList<string> AllowedCvExtensions,
    long MaxCvBytes,
    bool ExactlyOneCvRequired);

public sealed record WebsiteServiceRequestSettingsDto(
    bool Enabled,
    IReadOnlyList<string> AllowedAttachmentExtensions,
    int MaxAttachmentCount,
    long MaxAttachmentBytes,
    long MaxTotalAttachmentBytes);

public interface IWebsitePublicReadClient
{
    Task<WebsiteApiResponse<WebsiteSiteProfileDto>> GetSiteAsync(CancellationToken cancellationToken = default);

    Task<WebsiteApiResponse<IReadOnlyList<WebsiteDepartmentListItemDto>>> GetDepartmentsAsync(CancellationToken cancellationToken = default);

    Task<WebsiteApiResponse<WebsiteDepartmentDetailDto>> GetDepartmentAsync(string slug, CancellationToken cancellationToken = default);

    Task<WebsiteApiResponse<IReadOnlyList<WebsiteServiceListItemDto>>> GetServicesAsync(string? departmentSlug = null, CancellationToken cancellationToken = default);

    Task<WebsiteApiResponse<WebsiteCareerOpportunityPageDto>> GetCareerOpportunitiesAsync(int page = 1, int pageSize = 12, string? departmentSlug = null, string? engagementType = null, CancellationToken cancellationToken = default);

    Task<WebsiteApiResponse<WebsiteCareerOpportunityDetailDto>> GetCareerOpportunityAsync(string slug, CancellationToken cancellationToken = default);

    Task<WebsiteApiResponse<WebsitePortfolioPageDto>> GetPortfolioAsync(int page = 1, int pageSize = 12, string? departmentSlug = null, bool? featured = null, CancellationToken cancellationToken = default);

    Task<WebsiteApiResponse<WebsiteSubmissionSettingsDto>> GetSubmissionSettingsAsync(CancellationToken cancellationToken = default);
}

internal sealed class WebsitePublicReadClient(WebsiteApiTransport transport) : IWebsitePublicReadClient
{
    public Task<WebsiteApiResponse<WebsiteSiteProfileDto>> GetSiteAsync(CancellationToken cancellationToken = default) =>
        transport.GetPublicAsync<WebsiteSiteProfileDto>("/api/v1/site", cancellationToken);

    public Task<WebsiteApiResponse<IReadOnlyList<WebsiteDepartmentListItemDto>>> GetDepartmentsAsync(CancellationToken cancellationToken = default) =>
        transport.GetPublicAsync<IReadOnlyList<WebsiteDepartmentListItemDto>>("/api/v1/departments", cancellationToken);

    public Task<WebsiteApiResponse<WebsiteDepartmentDetailDto>> GetDepartmentAsync(string slug, CancellationToken cancellationToken = default) =>
        transport.GetPublicAsync<WebsiteDepartmentDetailDto>($"/api/v1/departments/{Uri.EscapeDataString(slug)}", cancellationToken);

    public Task<WebsiteApiResponse<IReadOnlyList<WebsiteServiceListItemDto>>> GetServicesAsync(string? departmentSlug = null, CancellationToken cancellationToken = default) =>
        transport.GetPublicAsync<IReadOnlyList<WebsiteServiceListItemDto>>(
            string.IsNullOrWhiteSpace(departmentSlug)
                ? "/api/v1/services"
                : $"/api/v1/services?department={Uri.EscapeDataString(departmentSlug)}",
            cancellationToken);

    public Task<WebsiteApiResponse<WebsiteCareerOpportunityPageDto>> GetCareerOpportunitiesAsync(int page = 1, int pageSize = 12, string? departmentSlug = null, string? engagementType = null, CancellationToken cancellationToken = default)
    {
        var query = $"?page={page}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(departmentSlug)) query += $"&department={Uri.EscapeDataString(departmentSlug)}";
        if (!string.IsNullOrWhiteSpace(engagementType)) query += $"&engagementType={Uri.EscapeDataString(engagementType)}";
        return transport.GetPublicAsync<WebsiteCareerOpportunityPageDto>($"/api/v1/career-opportunities{query}", cancellationToken);
    }

    public Task<WebsiteApiResponse<WebsiteCareerOpportunityDetailDto>> GetCareerOpportunityAsync(string slug, CancellationToken cancellationToken = default) =>
        transport.GetPublicAsync<WebsiteCareerOpportunityDetailDto>($"/api/v1/career-opportunities/{Uri.EscapeDataString(slug)}", cancellationToken);

    public Task<WebsiteApiResponse<WebsitePortfolioPageDto>> GetPortfolioAsync(int page = 1, int pageSize = 12, string? departmentSlug = null, bool? featured = null, CancellationToken cancellationToken = default)
    {
        var query = $"?page={page}&pageSize={pageSize}";
        if (!string.IsNullOrWhiteSpace(departmentSlug)) query += $"&department={Uri.EscapeDataString(departmentSlug)}";
        if (featured is not null) query += $"&featured={(featured.Value ? "true" : "false")}";
        return transport.GetPublicAsync<WebsitePortfolioPageDto>($"/api/v1/portfolio{query}", cancellationToken);
    }

    public Task<WebsiteApiResponse<WebsiteSubmissionSettingsDto>> GetSubmissionSettingsAsync(CancellationToken cancellationToken = default) =>
        transport.GetPublicAsync<WebsiteSubmissionSettingsDto>("/api/v1/submission-settings", cancellationToken);
}

