using A.Square.InternalSystem.Submissions.Application;

namespace A.Square.InternalSystem.WebsiteIntegration;

internal sealed class WebsiteSubmissionManagementService(WebsiteApiTransport transport) : ISubmissionManagementService
{
    public async Task<SubmissionOperationResult<CareerApplicationPageDto>> ListCareerApplicationsAsync(SubmissionListQuery query, SubmissionActorContext actor, CancellationToken cancellationToken) =>
        Map(await transport.GetAsync<CareerApplicationPageDto>(CareerPath(query), ToActor(actor), cancellationToken));

    public async Task<SubmissionOperationResult<CareerApplicationDetailDto>> GetCareerApplicationAsync(Guid id, SubmissionActorContext actor, CancellationToken cancellationToken) =>
        Map(await transport.GetAsync<CareerApplicationDetailDto>($"/api/internal-integration/v1/submissions/career-applications/{id:D}", ToActor(actor), cancellationToken));

    public async Task<SubmissionOperationResult<CareerApplicationDetailDto>> TransitionCareerApplicationAsync(Guid id, SubmissionTransitionCommand command, SubmissionActorContext actor, CancellationToken cancellationToken) =>
        Map(await transport.SendAsync<CareerApplicationDetailDto>(HttpMethod.Post, $"/api/internal-integration/v1/submissions/career-applications/{id:D}/transitions", command, ToActor(actor), cancellationToken));

    public async Task<SubmissionOperationResult<ServiceRequestPageDto>> ListServiceRequestsAsync(SubmissionListQuery query, SubmissionActorContext actor, CancellationToken cancellationToken) =>
        Map(await transport.GetAsync<ServiceRequestPageDto>(ServicePath(query), ToActor(actor), cancellationToken));

    public async Task<SubmissionOperationResult<ServiceRequestDetailDto>> GetServiceRequestAsync(Guid id, SubmissionActorContext actor, CancellationToken cancellationToken) =>
        Map(await transport.GetAsync<ServiceRequestDetailDto>($"/api/internal-integration/v1/submissions/service-requests/{id:D}", ToActor(actor), cancellationToken));

    public async Task<SubmissionOperationResult<ServiceRequestDetailDto>> TransitionServiceRequestAsync(Guid id, SubmissionTransitionCommand command, SubmissionActorContext actor, CancellationToken cancellationToken) =>
        Map(await transport.SendAsync<ServiceRequestDetailDto>(HttpMethod.Post, $"/api/internal-integration/v1/submissions/service-requests/{id:D}/transitions", command, ToActor(actor), cancellationToken));

    public async Task<SubmissionOperationResult<SubmissionFileDownload>> OpenCareerCvAsync(Guid id, SubmissionActorContext actor, CancellationToken cancellationToken) =>
        await MapStreamAsync(await transport.GetStreamAsync($"/api/internal-integration/v1/submissions/career-applications/{id:D}/cv", ToActor(actor), cancellationToken));

    public async Task<SubmissionOperationResult<SubmissionFileDownload>> OpenServiceAttachmentAsync(Guid id, Guid attachmentId, SubmissionActorContext actor, CancellationToken cancellationToken) =>
        await MapStreamAsync(await transport.GetStreamAsync($"/api/internal-integration/v1/submissions/service-requests/{id:D}/attachments/{attachmentId:D}", ToActor(actor), cancellationToken));

    private static WebsiteApiActor ToActor(SubmissionActorContext actor) => new(
        actor.TenantId,
        actor.ObjectId,
        actor.Subject,
        actor.Name,
        actor.CorrelationId,
        actor.BusinessRole,
        actor.DepartmentIds,
        actor.IsAdministrationCommitteeMember,
        actor.WorkflowScopes?.Select(scope => new WebsiteApiActorScope(scope.ApplicationRole, scope.DepartmentId, scope.ScopeGroupId)).ToArray());

    private static string CareerPath(SubmissionListQuery query) => BuildPath("career-applications", query, includeOpportunity: true, includeService: false);
    private static string ServicePath(SubmissionListQuery query) => BuildPath("service-requests", query, includeOpportunity: false, includeService: true);

    private static string BuildPath(string resource, SubmissionListQuery query, bool includeOpportunity, bool includeService)
    {
        var values = new List<string> { $"page={query.Page}", $"pageSize={query.PageSize}" };
        Add(values, "departmentId", query.DepartmentId?.ToString("D"));
        Add(values, "status", query.Status);
        Add(values, "referenceCode", query.ReferenceCode);
        if (includeOpportunity) Add(values, "opportunityId", query.OpportunityId?.ToString("D"));
        if (includeService) Add(values, "serviceId", query.ServiceId?.ToString("D"));
        Add(values, "createdFrom", query.CreatedFrom?.ToString("O"));
        Add(values, "createdTo", query.CreatedTo?.ToString("O"));
        return $"/api/internal-integration/v1/submissions/{resource}?{string.Join('&', values)}";
    }

    private static void Add(List<string> values, string name, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) values.Add($"{name}={Uri.EscapeDataString(value)}");
    }

    private static SubmissionOperationResult<T> Map<T>(WebsiteApiResponse<T> response) => response.Outcome switch
    {
        WebsiteApiOutcome.Success when response.Value is not null => SubmissionOperationResult<T>.Success(response.Value),
        WebsiteApiOutcome.NotFound => SubmissionOperationResult<T>.Failure(SubmissionOperationError.NotFound, response.ErrorCode ?? "ASQ-WEBSITE-SUBMISSION-NOT-FOUND"),
        WebsiteApiOutcome.Conflict => SubmissionOperationResult<T>.Failure(SubmissionOperationError.Conflict, response.ErrorCode ?? "ASQ-WEBSITE-SUBMISSION-CONFLICT"),
        WebsiteApiOutcome.Validation => SubmissionOperationResult<T>.Failure(SubmissionOperationError.Validation, response.ErrorCode ?? "ASQ-WEBSITE-SUBMISSION-VALIDATION"),
        WebsiteApiOutcome.Forbidden => SubmissionOperationResult<T>.Failure(SubmissionOperationError.Forbidden, response.ErrorCode ?? "ASQ-WEBSITE-SUBMISSIONS-FORBIDDEN"),
        WebsiteApiOutcome.Unavailable when string.Equals(response.ErrorCode, "ASQ-SUBMISSIONS-FORBIDDEN", StringComparison.Ordinal) => SubmissionOperationResult<T>.Failure(SubmissionOperationError.Forbidden, response.ErrorCode ?? "ASQ-SUBMISSIONS-FORBIDDEN"),
        _ => SubmissionOperationResult<T>.Failure(SubmissionOperationError.DependencyUnavailable, response.ErrorCode ?? "ASQ-WEBSITE-SUBMISSIONS-UNAVAILABLE"),
    };

    private static Task<SubmissionOperationResult<SubmissionFileDownload>> MapStreamAsync(WebsiteApiStreamResponse response)
    {
        if (response.Outcome != WebsiteApiOutcome.Success || response.Content is null)
        {
            var error = response.Outcome switch
            {
                WebsiteApiOutcome.NotFound => SubmissionOperationError.NotFound,
                WebsiteApiOutcome.Validation => SubmissionOperationError.Validation,
                WebsiteApiOutcome.Conflict => SubmissionOperationError.Conflict,
                WebsiteApiOutcome.Forbidden => SubmissionOperationError.Forbidden,
                WebsiteApiOutcome.Unavailable when string.Equals(response.ErrorCode, "ASQ-SUBMISSIONS-FORBIDDEN", StringComparison.Ordinal) => SubmissionOperationError.Forbidden,
                _ => SubmissionOperationError.DependencyUnavailable,
            };
            return Task.FromResult(SubmissionOperationResult<SubmissionFileDownload>.Failure(error, response.ErrorCode ?? "ASQ-WEBSITE-SUBMISSIONS-UNAVAILABLE"));
        }

        return Task.FromResult(SubmissionOperationResult<SubmissionFileDownload>.Success(new SubmissionFileDownload(
            response.Content,
            string.IsNullOrWhiteSpace(response.FileName) ? "download.bin" : Path.GetFileName(response.FileName),
            string.IsNullOrWhiteSpace(response.ContentType) ? "application/octet-stream" : response.ContentType,
            response.Length)));
    }
}
