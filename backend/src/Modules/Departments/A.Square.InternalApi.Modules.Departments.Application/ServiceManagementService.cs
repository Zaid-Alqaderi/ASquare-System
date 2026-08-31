using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalApi.Modules.Departments.Application;

public sealed class ServiceManagementService : IServiceManagementService
{
    private readonly PublicWebsiteDbContext _dbContext;

    public ServiceManagementService(PublicWebsiteDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ServiceOperationResult<IReadOnlyList<InternalServiceListItemDto>>> ListByDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        var query = await _dbContext.Set<Service>()
            .AsNoTracking()
            .Where(x => x.DepartmentId == departmentId)
            .OrderBy(x => x.DisplayOrder)
            .ThenByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

        var items = query.Select(x => new InternalServiceListItemDto(
            x.Id,
            x.DepartmentId,
            x.Slug,
            x.Title,
            x.IsPublished,
            x.DisplayOrder,
            x.IsArchived,
            x.RowVersion,
            x.CreatedAt,
            x.UpdatedAt))
            .ToList();

        return ServiceOperationResult<IReadOnlyList<InternalServiceListItemDto>>.Success(items);
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> GetAsync(
        Guid serviceId,
        CancellationToken cancellationToken)
    {
        var service = await _dbContext.Set<Service>()
            .AsNoTracking()
            .Include(x => x.ActiveDraftRevision)
            .Include(x => x.PublishedRevision)
            .FirstOrDefaultAsync(x => x.Id == serviceId, cancellationToken);

        if (service is null)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.NotFound, "ServiceNotFound");
        }

        return ServiceOperationResult<InternalServiceDetailDto>.Success(MapToDto(service));
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> CreateRootAsync(
        CreateServiceRootCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Slug) || string.IsNullOrWhiteSpace(command.Title))
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation, "RequiredFieldsMissing");
        }

        var departmentExists = await _dbContext.Set<Department>()
            .AnyAsync(x => x.Id == command.DepartmentId, cancellationToken);
        if (!departmentExists)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation, "DepartmentNotFound");
        }

        var service = new Service
        {
            Id = Guid.NewGuid(),
            DepartmentId = command.DepartmentId,
            Slug = command.Slug,
            Title = command.Title,
            Description = command.Description,
            IsPublished = false,
            DisplayOrder = command.DisplayOrder,
            IsArchived = false,
            RowVersion = 1,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        var revision = new ServiceRevision
        {
            Id = Guid.NewGuid(),
            ServiceId = service.Id,
            SchemaVersion = 1,
            ContentChecksum = ContentChecksumHelper.Compute(command.Title, command.Description),
            Title = command.Title,
            Description = command.Description,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedByTenantId = actor.TenantId,
            CreatedByObjectId = actor.ObjectId,
        };

        _dbContext.Set<Service>().Add(service);
        _dbContext.Set<ServiceRevision>().Add(revision);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Conflict, "SlugConflict");
        }

        service.ActiveDraftRevisionId = revision.Id;
        service.ActiveDraftRevision = revision;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return ServiceOperationResult<InternalServiceDetailDto>.Success(MapToDto(service));
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> SaveDraftAsync(
        Guid serviceId,
        SaveServiceDraftCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Title))
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(
                ServiceOperationError.Validation, "RequiredFieldsMissing");
        }

        var service = await _dbContext.Set<Service>()
            .Include(x => x.ActiveDraftRevision)
            .Include(x => x.PublishedRevision)
            .FirstOrDefaultAsync(x => x.Id == serviceId, cancellationToken);

        if (service is null)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.NotFound, "ServiceNotFound");

        if (service.RowVersion != command.ExpectedVersion)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");

        if (service.IsArchived)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Validation, "ArchivedServiceCannotBeEdited");

        var checksum = ContentChecksumHelper.Compute(command.Title, command.Description);
        
        if (service.ActiveDraftRevision?.ContentChecksum == checksum)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Success(MapToDto(service));
        }

        var revision = new ServiceRevision
        {
            Id = Guid.NewGuid(),
            ServiceId = service.Id,
            SchemaVersion = 1,
            ContentChecksum = checksum,
            Title = command.Title,
            Description = command.Description,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedByTenantId = actor.TenantId,
            CreatedByObjectId = actor.ObjectId,
        };

        service.ActiveDraftRevisionId = revision.Id;
        service.ActiveDraftRevision = revision;
        service.Title = command.Title;
        service.Description = command.Description;
        service.RowVersion++;
        service.UpdatedAt = DateTimeOffset.UtcNow;

        _dbContext.Set<ServiceRevision>().Add(revision);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");
        }

        return ServiceOperationResult<InternalServiceDetailDto>.Success(MapToDto(service));
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> PublishAsync(
        Guid serviceId,
        PublishServiceCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken)
    {
        var service = await _dbContext.Set<Service>()
            .Include(x => x.ActiveDraftRevision)
            .Include(x => x.PublishedRevision)
            .FirstOrDefaultAsync(x => x.Id == serviceId, cancellationToken);

        if (service is null)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.NotFound, "ServiceNotFound");

        if (service.RowVersion != command.ExpectedVersion)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");

        if (service.IsArchived)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Validation, "ArchivedServiceCannotBePublished");

        if (service.ActiveDraftRevisionId != command.RevisionId && service.PublishedRevisionId != command.RevisionId)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Validation, "InvalidRevisionId");

        service.PublishedRevisionId = command.RevisionId;
        if (service.ActiveDraftRevisionId == command.RevisionId)
        {
            service.PublishedRevision = service.ActiveDraftRevision;
        }
        else
        {
            var revision = await _dbContext.Set<ServiceRevision>().FindAsync(command.RevisionId);
            service.PublishedRevision = revision;
        }

        var eventId = Guid.NewGuid();
        var correlationId = Guid.NewGuid();

        await _dbContext.Database.ExecuteSqlRawAsync(
            "INSERT INTO service_publication_events (id, service_id, service_revision_id, actor_kind, entra_tenant_id, actor_object_id, correlation_id, published_at) " +
            "VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7})",
            new object[] { eventId, service.Id, command.RevisionId, "Human", actor.TenantId, actor.ObjectId, correlationId, DateTimeOffset.UtcNow },
            cancellationToken);

        service.IsPublished = true;
        service.PublishedEventId = eventId;
        service.RowVersion++;
        service.UpdatedAt = DateTimeOffset.UtcNow;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");
        }

        return ServiceOperationResult<InternalServiceDetailDto>.Success(MapToDto(service));
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> UnpublishAsync(
        Guid serviceId,
        UnpublishServiceCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken)
    {
        var service = await _dbContext.Set<Service>()
            .Include(x => x.ActiveDraftRevision)
            .Include(x => x.PublishedRevision)
            .FirstOrDefaultAsync(x => x.Id == serviceId, cancellationToken);

        if (service is null)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.NotFound, "ServiceNotFound");

        if (service.RowVersion != command.ExpectedVersion)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");

        if (!service.IsPublished)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Validation, "ServiceNotPublished");

        service.IsPublished = false;
        service.PublishedRevisionId = null;
        service.PublishedRevision = null;
        service.PublishedEventId = null;
        service.RowVersion++;
        service.UpdatedAt = DateTimeOffset.UtcNow;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");
        }

        return ServiceOperationResult<InternalServiceDetailDto>.Success(MapToDto(service));
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> ArchiveAsync(
        Guid serviceId,
        ArchiveServiceCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken)
    {
        var service = await _dbContext.Set<Service>()
            .Include(x => x.ActiveDraftRevision)
            .Include(x => x.PublishedRevision)
            .FirstOrDefaultAsync(x => x.Id == serviceId, cancellationToken);

        if (service is null)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.NotFound, "ServiceNotFound");

        if (service.RowVersion != command.ExpectedVersion)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");

        if (service.IsArchived)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Validation, "AlreadyArchived");

        service.IsArchived = true;
        service.IsPublished = false;
        service.PublishedRevisionId = null;
        service.PublishedRevision = null;
        service.UpdatedAt = DateTimeOffset.UtcNow;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");
        }

        return ServiceOperationResult<InternalServiceDetailDto>.Success(MapToDto(service));
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> RestoreDraftAsync(
        Guid serviceId,
        RestoreServiceCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken)
    {
        var service = await _dbContext.Set<Service>()
            .Include(x => x.ActiveDraftRevision)
            .Include(x => x.PublishedRevision)
            .FirstOrDefaultAsync(x => x.Id == serviceId, cancellationToken);

        if (service is null)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.NotFound, "ServiceNotFound");

        if (service.RowVersion != command.ExpectedVersion)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");

        if (service.IsArchived)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Validation, "ArchivedServiceCannotBeRestored");

        var revision = await _dbContext.Set<ServiceRevision>()
            .FirstOrDefaultAsync(x => x.Id == command.RevisionId && x.ServiceId == serviceId, cancellationToken);

        if (revision is null)
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.NotFound, "RevisionNotFound");

        service.ActiveDraftRevisionId = revision.Id;
        service.ActiveDraftRevision = revision;
        service.Title = revision.Title;
        service.Description = revision.Description;
        service.UpdatedAt = DateTimeOffset.UtcNow;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceOperationResult<InternalServiceDetailDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");
        }

        return ServiceOperationResult<InternalServiceDetailDto>.Success(MapToDto(service));
    }

    public async Task<ServiceOperationResult<InternalServiceCatalogDto>> GetCatalogAsync(
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        var catalog = await _dbContext.Set<ServiceCatalog>()
            .AsNoTracking()
            .Include(x => x.ActiveDraftRevision)
            .Include(x => x.PublishedRevision)
            .FirstOrDefaultAsync(x => x.DepartmentId == departmentId, cancellationToken);

        IReadOnlyList<ServiceCatalogEntry> entries = Array.Empty<ServiceCatalogEntry>();

        if (catalog is null)
        {
            // Auto-vivify empty catalog on read if it doesn't exist
            var departmentExists = await _dbContext.Set<Department>().AnyAsync(x => x.Id == departmentId, cancellationToken);
            if (!departmentExists)
                return ServiceOperationResult<InternalServiceCatalogDto>.Failure(ServiceOperationError.NotFound, "DepartmentNotFound");

            catalog = new ServiceCatalog
            {
                Id = Guid.NewGuid(),
                DepartmentId = departmentId,
                RowVersion = 0,
                IsArchived = false,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            };
        }
        else
        {
            var revisionIds = new List<Guid>();
            if (catalog.ActiveDraftRevisionId.HasValue) revisionIds.Add(catalog.ActiveDraftRevisionId.Value);
            if (catalog.PublishedRevisionId.HasValue && catalog.PublishedRevisionId != catalog.ActiveDraftRevisionId) revisionIds.Add(catalog.PublishedRevisionId.Value);
            
            if (revisionIds.Count > 0)
            {
                entries = await _dbContext.Set<ServiceCatalogEntry>()
                    .AsNoTracking()
                    .Where(e => revisionIds.Contains(e.ServiceCatalogRevisionId))
                    .ToListAsync(cancellationToken);
            }
        }

        return ServiceOperationResult<InternalServiceCatalogDto>.Success(MapCatalogToDto(catalog, entries));
    }

    public async Task<ServiceOperationResult<InternalServiceCatalogDto>> SaveCatalogDraftAsync(
        Guid departmentId,
        SaveServiceCatalogDraftCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken)
    {
        var catalog = await _dbContext.Set<ServiceCatalog>()
            .Include(x => x.ActiveDraftRevision)
            .Include(x => x.PublishedRevision)
            .FirstOrDefaultAsync(x => x.DepartmentId == departmentId, cancellationToken);

        if (catalog is null)
        {
            var departmentExists = await _dbContext.Set<Department>().AnyAsync(x => x.Id == departmentId, cancellationToken);
            if (!departmentExists)
                return ServiceOperationResult<InternalServiceCatalogDto>.Failure(ServiceOperationError.NotFound, "DepartmentNotFound");

            catalog = new ServiceCatalog
            {
                Id = Guid.NewGuid(),
                DepartmentId = departmentId,
                RowVersion = 0,
                IsArchived = false,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            };
            _dbContext.Set<ServiceCatalog>().Add(catalog);
        }

        if (catalog.RowVersion != command.ExpectedVersion)
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");

        if (catalog.IsArchived)
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(ServiceOperationError.Validation, "ArchivedCatalogCannotBeEdited");

        var revision = new ServiceCatalogRevision
        {
            Id = Guid.NewGuid(),
            ServiceCatalogId = catalog.Id,
            DepartmentId = departmentId,
            SchemaVersion = 1,
            ContentChecksum = string.Join(",", command.ServiceIds),
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedByTenantId = actor.TenantId,
            CreatedByObjectId = actor.ObjectId,
        };

        var entries = command.ServiceIds.Select((serviceId, index) => new ServiceCatalogEntry
        {
            Id = Guid.NewGuid(),
            ServiceCatalogRevisionId = revision.Id,
            DepartmentId = departmentId,
            ServiceId = serviceId,
            DisplayOrder = index + 1
        }).ToList();

        catalog.ActiveDraftRevisionId = revision.Id;
        catalog.ActiveDraftRevision = revision;
        catalog.UpdatedAt = DateTimeOffset.UtcNow;

        _dbContext.Set<ServiceCatalogRevision>().Add(revision);
        _dbContext.Set<ServiceCatalogEntry>().AddRange(entries);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");
        }

        // We only care about mapped entries for returning the DTO
        var allEntriesToReturn = new List<ServiceCatalogEntry>(entries);
        if (catalog.PublishedRevisionId.HasValue && catalog.PublishedRevisionId != revision.Id)
        {
            var publishedEntries = await _dbContext.Set<ServiceCatalogEntry>()
                .AsNoTracking()
                .Where(e => e.ServiceCatalogRevisionId == catalog.PublishedRevisionId.Value)
                .ToListAsync(cancellationToken);
            allEntriesToReturn.AddRange(publishedEntries);
        }

        return ServiceOperationResult<InternalServiceCatalogDto>.Success(MapCatalogToDto(catalog, allEntriesToReturn));
    }

    public async Task<ServiceOperationResult<InternalServiceCatalogDto>> PublishCatalogAsync(
        Guid departmentId,
        PublishServiceCatalogCommand command,
        ServiceActorContext actor,
        CancellationToken cancellationToken)
    {
        var catalog = await _dbContext.Set<ServiceCatalog>()
            .Include(x => x.ActiveDraftRevision)
            .Include(x => x.PublishedRevision)
            .FirstOrDefaultAsync(x => x.DepartmentId == departmentId, cancellationToken);

        if (catalog is null)
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(ServiceOperationError.NotFound, "CatalogNotFound");

        if (catalog.RowVersion != command.ExpectedVersion)
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");

        if (catalog.IsArchived)
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(ServiceOperationError.Validation, "ArchivedCatalogCannotBePublished");

        if (catalog.ActiveDraftRevisionId != command.RevisionId && catalog.PublishedRevisionId != command.RevisionId)
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(ServiceOperationError.Validation, "InvalidRevisionId");

        catalog.PublishedRevisionId = command.RevisionId;
        if (catalog.ActiveDraftRevisionId == command.RevisionId)
        {
            catalog.PublishedRevision = catalog.ActiveDraftRevision;
        }

        catalog.UpdatedAt = DateTimeOffset.UtcNow;

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceOperationResult<InternalServiceCatalogDto>.Failure(ServiceOperationError.Conflict, "ConcurrencyConflict");
        }

        var revisionIds = new List<Guid>();
        if (catalog.ActiveDraftRevisionId.HasValue) revisionIds.Add(catalog.ActiveDraftRevisionId.Value);
        if (catalog.PublishedRevisionId.HasValue && catalog.PublishedRevisionId != catalog.ActiveDraftRevisionId) revisionIds.Add(catalog.PublishedRevisionId.Value);

        IReadOnlyList<ServiceCatalogEntry> entries = Array.Empty<ServiceCatalogEntry>();
        if (revisionIds.Count > 0)
        {
            entries = await _dbContext.Set<ServiceCatalogEntry>()
                .AsNoTracking()
                .Where(e => revisionIds.Contains(e.ServiceCatalogRevisionId))
                .ToListAsync(cancellationToken);
        }

        return ServiceOperationResult<InternalServiceCatalogDto>.Success(MapCatalogToDto(catalog, entries));
    }

    private static InternalServiceDetailDto MapToDto(Service service)
    {
        return new InternalServiceDetailDto(
            service.Id,
            service.DepartmentId,
            service.Slug,
            service.Title,
            service.Description,
            service.IsPublished,
            service.DisplayOrder,
            service.IsArchived,
            service.RowVersion,
            service.ActiveDraftRevision != null ? MapRevisionToDto(service.ActiveDraftRevision) : null,
            service.PublishedRevision != null ? MapRevisionToDto(service.PublishedRevision) : null,
            service.CreatedAt,
            service.UpdatedAt);
    }

    private static InternalServiceRevisionDto MapRevisionToDto(ServiceRevision revision)
    {
        return new InternalServiceRevisionDto(
            revision.Id,
            revision.Title,
            revision.Description,
            revision.CreatedAt,
            revision.CreatedByTenantId,
            revision.CreatedByObjectId);
    }

    private static InternalServiceCatalogDto MapCatalogToDto(ServiceCatalog catalog, IReadOnlyList<ServiceCatalogEntry> entries)
    {
        return new InternalServiceCatalogDto(
            catalog.Id,
            catalog.DepartmentId,
            catalog.RowVersion,
            catalog.IsArchived,
            catalog.ActiveDraftRevision != null ? MapCatalogRevisionToDto(catalog.ActiveDraftRevision, entries) : null,
            catalog.PublishedRevision != null ? MapCatalogRevisionToDto(catalog.PublishedRevision, entries) : null,
            catalog.CreatedAt,
            catalog.UpdatedAt);
    }

    private static InternalServiceCatalogRevisionDto MapCatalogRevisionToDto(ServiceCatalogRevision revision, IReadOnlyList<ServiceCatalogEntry> allEntries)
    {
        var revisionEntries = allEntries.Where(e => e.ServiceCatalogRevisionId == revision.Id).ToList();
        return new InternalServiceCatalogRevisionDto(
            revision.Id,
            revisionEntries.Select(e => new InternalServiceCatalogEntryDto(e.ServiceId, e.DisplayOrder)).ToList(),
            revision.CreatedAt,
            revision.CreatedByTenantId,
            revision.CreatedByObjectId);
    }
}
