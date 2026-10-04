using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Services.Domain;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceManagement;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.ServiceManagement;

internal sealed class ServiceManagementQueryHandler(IInternalSystemDbSession dbContext) : IServiceManagementQueries
{
    public async Task<ServiceOperationResult<IReadOnlyList<InternalServiceListItemDto>>> ListByDepartmentAsync(
        Guid departmentId,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        _ = actor;
        var items = await dbContext.Set<Service>()
            .AsNoTracking()
            .Where(service => service.DepartmentId == departmentId)
            .OrderBy(service => service.DisplayOrder)
            .ThenByDescending(service => service.CreatedAt)
            .Select(service => new InternalServiceListItemDto(
                service.Id,
                service.DepartmentId,
                service.Slug,
                service.Title,
                service.IsPublished,
                service.DisplayOrder,
                service.IsArchived,
                service.RowVersion,
                service.CreatedAt,
                service.UpdatedAt))
            .ToListAsync(cancellationToken);

        return ServiceOperationResult<IReadOnlyList<InternalServiceListItemDto>>.Success(items);
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> GetAsync(
        Guid serviceId,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        _ = actor;
        var service = await ServiceManagementModel.LoadServiceAsync(dbContext, serviceId, tracking: false, cancellationToken);
        return service is null
            ? ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.NotFound, "not_found")
            : ServiceOperationResult<InternalServiceDetailDto>.Success(ServiceManagementModel.MapService(service));
    }

    public async Task<ServiceOperationResult<InternalServiceCatalogDto>> GetCatalogAsync(
        Guid departmentId,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        _ = actor;
        var catalog = await ServiceManagementModel.LoadCatalogAsync(dbContext, departmentId, tracking: false, cancellationToken);
        if (catalog is null)
        {
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(
                ServiceOperationError.NotFound,
                "not_found");
        }

        var entries = await ServiceManagementModel.LoadCatalogEntriesAsync(dbContext, catalog, cancellationToken);
        return ServiceOperationResult<InternalServiceCatalogDto>.Success(
            ServiceManagementModel.MapCatalog(catalog, entries));
    }
}
