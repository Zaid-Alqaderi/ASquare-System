using System.Text.RegularExpressions;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Organization.Application.ServiceManagement;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Services.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Organization.Infrastructure.ServiceManagement;

internal sealed class EfServiceManagementService(InternalSystemDbContext dbContext) : IServiceManagementService
{
    private static readonly Regex SlugPattern = new(
        "^[a-z0-9]+(-[a-z0-9]+)*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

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
        var service = await LoadServiceAsync(serviceId, tracking: false, cancellationToken);
        return service is null
            ? ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.NotFound, "not_found")
            : ServiceOperationResult<InternalServiceDetailDto>.Success(MapService(service));
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> CreateRootAsync(
        CreateServiceRootCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        var validation = ValidateServiceContent(command.Slug, command.Title, command.Description, command.DisplayOrder);
        if (validation is not null)
        {
            return validation;
        }

        var departmentExists = await dbContext.Departments
            .AsNoTracking()
            .AnyAsync(
                department => department.Id == command.DepartmentId && department.IsActive,
                cancellationToken);
        if (!departmentExists)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.NotFound,
                "department_not_found");
        }

        var slugTaken = await dbContext.Set<Service>()
            .AsNoTracking()
            .AnyAsync(
                service => service.DepartmentId == command.DepartmentId && service.Slug == command.Slug,
                cancellationToken);
        if (slugTaken)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Conflict,
                "slug_conflict");
        }

        var now = DateTimeOffset.UtcNow;
        var serviceId = Guid.NewGuid();
        var revisionId = Guid.NewGuid();
        var title = command.Title.Trim();
        var description = command.Description.Trim();
        var slug = command.Slug.Trim();

        var service = new Service
        {
            Id = serviceId,
            DepartmentId = command.DepartmentId,
            Slug = slug,
            Title = title,
            Description = description,
            IsPublished = false,
            DisplayOrder = command.DisplayOrder,
            IsArchived = false,
            RowVersion = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };

        var revision = new ServiceRevision
        {
            Id = revisionId,
            ServiceId = serviceId,
            SchemaVersion = 1,
            ContentChecksum = ServiceContentChecksum.ForService(title, description),
            Title = title,
            Description = description,
            CreatedAt = now,
            CreatedByTenantId = InternalPublicationActor.LocalTenantId,
            CreatedByObjectId = actor.EmployeeId,
        };

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            dbContext.Set<Service>().Add(service);
            dbContext.Set<ServiceRevision>().Add(revision);
            await dbContext.SaveChangesAsync(cancellationToken);

            service.ActiveDraftRevisionId = revisionId;
            service.ActiveDraftRevision = revision;
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Conflict,
                "slug_conflict");
        }

        return ServiceOperationResult<InternalServiceDetailDto>.Success(MapService(service));
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> SaveDraftAsync(
        Guid serviceId,
        SaveServiceDraftCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        var title = command.Title?.Trim() ?? string.Empty;
        var description = command.Description?.Trim() ?? string.Empty;
        if (title.Length is < 1 or > 160)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation,
                "invalid_title");
        }

        if (description.Length is < 1 or > 8000)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation,
                "invalid_description");
        }

        var service = await LoadServiceAsync(serviceId, tracking: true, cancellationToken);
        if (service is null)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.NotFound, "not_found");
        }

        if (service.RowVersion != command.ExpectedVersion)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Conflict,
                "version_conflict");
        }

        if (service.IsArchived)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation,
                "archived");
        }

        var now = DateTimeOffset.UtcNow;
        var revision = new ServiceRevision
        {
            Id = Guid.NewGuid(),
            ServiceId = service.Id,
            SchemaVersion = 1,
            ContentChecksum = ServiceContentChecksum.ForService(title, description),
            Title = title,
            Description = description,
            CreatedAt = now,
            CreatedByTenantId = InternalPublicationActor.LocalTenantId,
            CreatedByObjectId = actor.EmployeeId,
        };

        dbContext.Set<ServiceRevision>().Add(revision);
        service.ActiveDraftRevisionId = revision.Id;
        service.ActiveDraftRevision = revision;
        service.RowVersion += 1;
        service.UpdatedAt = now;

        await dbContext.SaveChangesAsync(cancellationToken);
        return ServiceOperationResult<InternalServiceDetailDto>.Success(MapService(service));
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> PublishAsync(
        Guid serviceId,
        PublishServiceCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        var service = await LoadServiceAsync(serviceId, tracking: true, cancellationToken);
        if (service is null)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.NotFound, "not_found");
        }

        if (service.RowVersion != command.ExpectedVersion)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Conflict,
                "version_conflict");
        }

        if (service.IsArchived)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation,
                "archived");
        }

        var revision = await dbContext.Set<ServiceRevision>()
            .FirstOrDefaultAsync(
                item => item.Id == command.RevisionId && item.ServiceId == serviceId,
                cancellationToken);
        if (revision is null)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation,
                "revision_not_found");
        }

        var now = DateTimeOffset.UtcNow;
        var publication = new ServicePublicationEvent
        {
            Id = Guid.NewGuid(),
            ServiceId = service.Id,
            ServiceRevisionId = revision.Id,
            ActorKind = PublicationActorKinds.Human,
            EntraTenantId = InternalPublicationActor.LocalTenantId,
            ActorObjectId = actor.EmployeeId,
            CorrelationId = actor.CorrelationId,
            PublishedAt = now,
        };

        dbContext.Set<ServicePublicationEvent>().Add(publication);
        service.PublishedRevisionId = revision.Id;
        service.PublishedRevision = revision;
        service.PublishedEventId = publication.Id;
        service.IsPublished = true;
        service.Title = revision.Title;
        service.Description = revision.Description;
        service.RowVersion += 1;
        service.UpdatedAt = now;

        await dbContext.SaveChangesAsync(cancellationToken);
        return ServiceOperationResult<InternalServiceDetailDto>.Success(MapService(service));
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> UnpublishAsync(
        Guid serviceId,
        UnpublishServiceCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        _ = actor;
        var service = await LoadServiceAsync(serviceId, tracking: true, cancellationToken);
        if (service is null)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.NotFound, "not_found");
        }

        if (service.RowVersion != command.ExpectedVersion)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Conflict,
                "version_conflict");
        }

        if (!service.IsPublished)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Conflict,
                "not_published");
        }

        service.IsPublished = false;
        service.RowVersion += 1;
        service.UpdatedAt = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
        return ServiceOperationResult<InternalServiceDetailDto>.Success(MapService(service));
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> ArchiveAsync(
        Guid serviceId,
        ArchiveServiceCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        _ = actor;
        var service = await LoadServiceAsync(serviceId, tracking: true, cancellationToken);
        if (service is null)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.NotFound, "not_found");
        }

        if (service.RowVersion != command.ExpectedVersion)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Conflict,
                "version_conflict");
        }

        if (service.IsArchived)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation,
                "already_archived");
        }

        service.IsArchived = true;
        service.IsPublished = false;
        service.RowVersion += 1;
        service.UpdatedAt = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
        return ServiceOperationResult<InternalServiceDetailDto>.Success(MapService(service));
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> RestoreDraftAsync(
        Guid serviceId,
        RestoreServiceCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        var service = await LoadServiceAsync(serviceId, tracking: true, cancellationToken);
        if (service is null)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.NotFound, "not_found");
        }

        if (service.RowVersion != command.ExpectedVersion)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Conflict,
                "version_conflict");
        }

        if (!service.IsArchived)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation,
                "not_archived");
        }

        var source = await dbContext.Set<ServiceRevision>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.Id == command.RevisionId && item.ServiceId == serviceId,
                cancellationToken);
        if (source is null)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation,
                "revision_not_found");
        }

        var now = DateTimeOffset.UtcNow;
        var revision = new ServiceRevision
        {
            Id = Guid.NewGuid(),
            ServiceId = service.Id,
            SchemaVersion = source.SchemaVersion,
            ContentChecksum = source.ContentChecksum,
            Title = source.Title,
            Description = source.Description,
            CreatedAt = now,
            CreatedByTenantId = InternalPublicationActor.LocalTenantId,
            CreatedByObjectId = actor.EmployeeId,
        };

        dbContext.Set<ServiceRevision>().Add(revision);
        service.ActiveDraftRevisionId = revision.Id;
        service.ActiveDraftRevision = revision;
        service.IsArchived = false;
        service.RowVersion += 1;
        service.UpdatedAt = now;

        await dbContext.SaveChangesAsync(cancellationToken);
        return ServiceOperationResult<InternalServiceDetailDto>.Success(MapService(service));
    }

    public async Task<ServiceOperationResult<InternalServiceCatalogDto>> GetCatalogAsync(
        Guid departmentId,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        _ = actor;
        var catalog = await LoadCatalogAsync(departmentId, tracking: false, cancellationToken);
        if (catalog is null)
        {
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(
                ServiceOperationError.NotFound,
                "not_found");
        }

        var entries = await LoadCatalogEntriesAsync(catalog, cancellationToken);
        return ServiceOperationResult<InternalServiceCatalogDto>.Success(MapCatalog(catalog, entries));
    }

    public async Task<ServiceOperationResult<InternalServiceCatalogDto>> SaveCatalogDraftAsync(
        Guid departmentId,
        SaveServiceCatalogDraftCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        if (command.ServiceIds.Count != command.ServiceIds.Distinct().Count())
        {
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(
                ServiceOperationError.Validation,
                "invalid_service_ids");
        }

        var departmentExists = await dbContext.Departments
            .AsNoTracking()
            .AnyAsync(
                department => department.Id == departmentId && department.IsActive,
                cancellationToken);
        if (!departmentExists)
        {
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(
                ServiceOperationError.NotFound,
                "department_not_found");
        }

        if (command.ServiceIds.Count > 0)
        {
            var matched = await dbContext.Set<Service>()
                .AsNoTracking()
                .Where(service =>
                    service.DepartmentId == departmentId &&
                    !service.IsArchived &&
                    command.ServiceIds.Contains(service.Id))
                .Select(service => service.Id)
                .ToListAsync(cancellationToken);

            if (matched.Count != command.ServiceIds.Count)
            {
                return ServiceOperationResult<InternalServiceCatalogDto>.Failure(
                    ServiceOperationError.Validation,
                    "unknown_or_archived_service");
            }
        }

        var catalog = await LoadCatalogAsync(departmentId, tracking: true, cancellationToken);
        var creating = catalog is null;
        if (creating)
        {
            if (command.ExpectedVersion != 0)
            {
                return ServiceOperationResult<InternalServiceCatalogDto>.Failure(
                    ServiceOperationError.Conflict,
                    "version_conflict");
            }

            catalog = new ServiceCatalog
            {
                Id = Guid.NewGuid(),
                DepartmentId = departmentId,
                IsArchived = false,
                RowVersion = 0,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            };
        }
        else if (catalog!.RowVersion != command.ExpectedVersion)
        {
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(
                ServiceOperationError.Conflict,
                "version_conflict");
        }

        if (catalog.IsArchived)
        {
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(
                ServiceOperationError.Validation,
                "archived");
        }

        var now = DateTimeOffset.UtcNow;
        var revision = new ServiceCatalogRevision
        {
            Id = Guid.NewGuid(),
            ServiceCatalogId = catalog.Id,
            DepartmentId = departmentId,
            SchemaVersion = 1,
            ContentChecksum = ServiceContentChecksum.ForCatalog(command.ServiceIds),
            CreatedAt = now,
            CreatedByTenantId = InternalPublicationActor.LocalTenantId,
            CreatedByObjectId = actor.EmployeeId,
        };

        var entries = command.ServiceIds
            .Select((serviceId, index) => new ServiceCatalogEntry
            {
                Id = Guid.NewGuid(),
                ServiceCatalogRevisionId = revision.Id,
                DepartmentId = departmentId,
                ServiceId = serviceId,
                DisplayOrder = index,
            })
            .ToList();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            if (creating)
            {
                dbContext.Set<ServiceCatalog>().Add(catalog);
            }

            dbContext.Set<ServiceCatalogRevision>().Add(revision);
            dbContext.Set<ServiceCatalogEntry>().AddRange(entries);
            await dbContext.SaveChangesAsync(cancellationToken);

            catalog.ActiveDraftRevisionId = revision.Id;
            catalog.ActiveDraftRevision = revision;
            catalog.RowVersion += 1;
            catalog.UpdatedAt = now;
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(
                ServiceOperationError.Conflict,
                "version_conflict");
        }

        var allEntries = await LoadCatalogEntriesAsync(catalog, cancellationToken);
        return ServiceOperationResult<InternalServiceCatalogDto>.Success(MapCatalog(catalog, allEntries));
    }

    public async Task<ServiceOperationResult<InternalServiceCatalogDto>> PublishCatalogAsync(
        Guid departmentId,
        PublishServiceCatalogCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        var catalog = await LoadCatalogAsync(departmentId, tracking: true, cancellationToken);
        if (catalog is null)
        {
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(
                ServiceOperationError.NotFound,
                "not_found");
        }

        if (catalog.RowVersion != command.ExpectedVersion)
        {
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(
                ServiceOperationError.Conflict,
                "version_conflict");
        }

        if (catalog.IsArchived)
        {
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(
                ServiceOperationError.Validation,
                "archived");
        }

        var revision = await dbContext.Set<ServiceCatalogRevision>()
            .FirstOrDefaultAsync(
                item => item.Id == command.RevisionId && item.ServiceCatalogId == catalog.Id,
                cancellationToken);
        if (revision is null)
        {
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(
                ServiceOperationError.Validation,
                "revision_not_found");
        }

        var now = DateTimeOffset.UtcNow;
        var publication = new ServiceCatalogPublicationEvent
        {
            Id = Guid.NewGuid(),
            ServiceCatalogId = catalog.Id,
            ServiceCatalogRevisionId = revision.Id,
            ActorKind = PublicationActorKinds.Human,
            EntraTenantId = InternalPublicationActor.LocalTenantId,
            ActorObjectId = actor.EmployeeId,
            CorrelationId = actor.CorrelationId,
            PublishedAt = now,
        };

        dbContext.Set<ServiceCatalogPublicationEvent>().Add(publication);
        catalog.PublishedRevisionId = revision.Id;
        catalog.PublishedRevision = revision;
        catalog.PublishedEventId = publication.Id;
        catalog.RowVersion += 1;
        catalog.UpdatedAt = now;

        await dbContext.SaveChangesAsync(cancellationToken);
        var entries = await LoadCatalogEntriesAsync(catalog, cancellationToken);
        return ServiceOperationResult<InternalServiceCatalogDto>.Success(MapCatalog(catalog, entries));
    }

    private async Task<Service?> LoadServiceAsync(
        Guid serviceId,
        bool tracking,
        CancellationToken cancellationToken)
    {
        var query = tracking
            ? dbContext.Set<Service>().AsQueryable()
            : dbContext.Set<Service>().AsNoTracking();

        return await query
            .Include(service => service.ActiveDraftRevision)
            .Include(service => service.PublishedRevision)
            .FirstOrDefaultAsync(service => service.Id == serviceId, cancellationToken);
    }

    private async Task<ServiceCatalog?> LoadCatalogAsync(
        Guid departmentId,
        bool tracking,
        CancellationToken cancellationToken)
    {
        var query = tracking
            ? dbContext.Set<ServiceCatalog>().AsQueryable()
            : dbContext.Set<ServiceCatalog>().AsNoTracking();

        return await query
            .Include(catalog => catalog.ActiveDraftRevision)
            .Include(catalog => catalog.PublishedRevision)
            .FirstOrDefaultAsync(catalog => catalog.DepartmentId == departmentId, cancellationToken);
    }

    private async Task<IReadOnlyList<ServiceCatalogEntry>> LoadCatalogEntriesAsync(
        ServiceCatalog catalog,
        CancellationToken cancellationToken)
    {
        var revisionIds = new List<Guid>();
        if (catalog.ActiveDraftRevisionId is Guid draftId)
        {
            revisionIds.Add(draftId);
        }

        if (catalog.PublishedRevisionId is Guid publishedId &&
            catalog.PublishedRevisionId != catalog.ActiveDraftRevisionId)
        {
            revisionIds.Add(publishedId);
        }

        if (revisionIds.Count == 0)
        {
            return Array.Empty<ServiceCatalogEntry>();
        }

        return await dbContext.Set<ServiceCatalogEntry>()
            .AsNoTracking()
            .Where(entry => revisionIds.Contains(entry.ServiceCatalogRevisionId))
            .OrderBy(entry => entry.DisplayOrder)
            .ToListAsync(cancellationToken);
    }

    private static ServiceOperationResult<InternalServiceDetailDto>? ValidateServiceContent(
        string slug,
        string title,
        string description,
        int displayOrder)
    {
        var normalizedSlug = slug?.Trim() ?? string.Empty;
        if (normalizedSlug.Length is < 1 or > 100 || !SlugPattern.IsMatch(normalizedSlug))
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation,
                "invalid_slug");
        }

        var normalizedTitle = title?.Trim() ?? string.Empty;
        if (normalizedTitle.Length is < 1 or > 160)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation,
                "invalid_title");
        }

        var normalizedDescription = description?.Trim() ?? string.Empty;
        if (normalizedDescription.Length is < 1 or > 8000)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation,
                "invalid_description");
        }

        if (displayOrder is < 0 or > 999_999)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation,
                "invalid_display_order");
        }

        return null;
    }

    private static InternalServiceDetailDto MapService(Service service) =>
        new(
            service.Id,
            service.DepartmentId,
            service.Slug,
            service.Title,
            service.Description,
            service.IsPublished,
            service.DisplayOrder,
            service.IsArchived,
            service.RowVersion,
            service.ActiveDraftRevision is null ? null : MapRevision(service.ActiveDraftRevision),
            service.PublishedRevision is null ? null : MapRevision(service.PublishedRevision),
            service.CreatedAt,
            service.UpdatedAt);

    private static InternalServiceRevisionDto MapRevision(ServiceRevision revision) =>
        new(
            revision.Id,
            revision.Title,
            revision.Description,
            revision.CreatedAt,
            revision.CreatedByTenantId,
            revision.CreatedByObjectId);

    private static InternalServiceCatalogDto MapCatalog(
        ServiceCatalog catalog,
        IReadOnlyList<ServiceCatalogEntry> entries) =>
        new(
            catalog.Id,
            catalog.DepartmentId,
            catalog.RowVersion,
            catalog.IsArchived,
            catalog.ActiveDraftRevision is null
                ? null
                : MapCatalogRevision(catalog.ActiveDraftRevision, entries),
            catalog.PublishedRevision is null
                ? null
                : MapCatalogRevision(catalog.PublishedRevision, entries),
            catalog.CreatedAt,
            catalog.UpdatedAt);

    private static InternalServiceCatalogRevisionDto MapCatalogRevision(
        ServiceCatalogRevision revision,
        IReadOnlyList<ServiceCatalogEntry> allEntries) =>
        new(
            revision.Id,
            allEntries
                .Where(entry => entry.ServiceCatalogRevisionId == revision.Id)
                .OrderBy(entry => entry.DisplayOrder)
                .Select(entry => new InternalServiceCatalogEntryDto(entry.ServiceId, entry.DisplayOrder))
                .ToList(),
            revision.CreatedAt,
            revision.CreatedByTenantId,
            revision.CreatedByObjectId);
}
