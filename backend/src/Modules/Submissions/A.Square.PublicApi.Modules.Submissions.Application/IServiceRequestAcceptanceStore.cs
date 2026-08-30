using A.Square.PublicApi.Modules.Submissions.Domain;

namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class ServiceRequestAcceptanceRecord
{
    public required ServiceRequest Request { get; init; }

    public IReadOnlyList<ServiceRequestAttachment> Attachments { get; init; } = [];
}

public interface IServiceRequestAcceptanceStore
{
    Task<ServiceRequestAcceptanceRecord?> FindByIdempotencyKeyAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken);

    Task<ServiceRequestAcceptanceRecord> InsertAsync(
        ServiceRequestAcceptanceInsertRequest request,
        CancellationToken cancellationToken);
}

public sealed class ServiceRequestAcceptanceInsertRequest
{
    public required ServiceRequest Request { get; init; }

    public required IReadOnlyList<ServiceRequestAttachment> Attachments { get; init; }

    public ServiceRequestStatusHistory? InitialHistory { get; init; }

    public required IReadOnlyList<NotificationOutbox> OutboxRows { get; init; }

    public required string DepartmentSlug { get; init; }

    public string? ServiceSlug { get; init; }

    public required Func<ServiceRequest, IReadOnlyList<NotificationOutbox>> RebuildOutbox { get; init; }
}
