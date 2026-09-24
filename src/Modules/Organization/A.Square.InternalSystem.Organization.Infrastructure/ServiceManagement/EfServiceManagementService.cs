using System.Text.RegularExpressions;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Organization.Application.ServiceManagement;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Services.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Organization.Infrastructure.ServiceManagement;

internal sealed partial class EfServiceManagementService(
    InternalSystemDbContext dbContext,
    TimeProvider timeProvider) : IServiceManagementService
{
    private const int SchemaVersion = 1;
    private const int MaxSlugLength = 100;
    private const int MaxTitleLength = 160;
    private const int MaxDescriptionLength = 8000;
    private const int MaxDisplayOrder = 999_999;

    public async Task<ServiceOperationResult<Guid>> GetServiceDepartmentAsync(
        Guid serviceId,
        CancellationToken cancellationToken)
    {
        var departmentId = await dbContext.Set<Service>()
            .AsNoTracking()
            .Where(service => service.Id == serviceId)
            .Select(service => (Guid?)service.DepartmentId)
            .SingleOrDefaultAsync(cancellationToken);
        return departmentId is null
            ? ServiceOperationResult<Guid>.Failure(ServiceOperationError.NotFound, "service_not_found")
            : ServiceOperationResult<Guid>.Success(departmentId.Value);
    }

    public async Task<ServiceOperationResult<IReadOnlyList<InternalServiceListItemDto>>> ListByDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        var services = await dbContext.Set<Service>()
            .AsNoTracking()
            .Where(service => service.DepartmentId == departmentId)
            .OrderBy(service => service.DisplayOrder)
            .ThenBy(service => service.Slug)
            .ToListAsync(cancellationToken);

        IReadOnlyList<InternalServiceListItemDto> items = services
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
            .ToList();
        return ServiceOperationResult<IReadOnlyList<InternalServiceListItemDto>>.Success(items);
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> GetAsync(
        Guid serviceId,
        CancellationToken cancellationToken)
    {
        var service = await LoadServiceAsync(serviceId, tracking: false, cancellationToken);
        return service is null
            ? Failure(ServiceOperationError.NotFound, "service_not_found")
            : ServiceOperationResult<InternalServiceDetailDto>.Success(ToDetail(service));
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> CreateRootAsync(
        CreateServiceRootCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var slug = command.Slug?.Trim() ?? string.Empty;
        var title = command.Title?.Trim() ?? string.Empty;
        var description = command.Description?.Trim() ?? string.Empty;
        if (slug.Length is 0 or > MaxSlugLength || !SlugPattern().IsMatch(slug))
        {
            return Failure(ServiceOperationError.Validation, "invalid_slug");
        }

        if (title.Length is 0 or > MaxTitleLength)
        {
            return Failure(ServiceOperationError.Validation, "invalid_title");
        }

        if (description.Length is 0 or > MaxDescriptionLength)
        {
            return Failure(ServiceOperationError.Validation, "invalid_description");
        }

        if (command.DisplayOrder is < 0 or > MaxDisplayOrder)
        {
            return Failure(ServiceOperationError.Validation, "invalid_display_order");
        }

        var department = await dbContext.Departments
            .AsNoTracking()
            .Where(candidate => candidate.Id == command.DepartmentId)
            .Select(candidate => new { candidate.IsActive })
            .SingleOrDefaultAsync(cancellationToken);
        if (department is null)
        {
            return Failure(ServiceOperationError.NotFound, "department_not_found");
        }

        if (!department.IsActive)
        {
            return Failure(ServiceOperationError.Validation, "department_inactive");
        }

        var slugTaken = await dbContext.Set<Service>()
            .AnyAsync(service => service.DepartmentId == command.DepartmentId && service.Slug == slug, cancellationToken);
        if (slugTaken)
        {
            return Failure(ServiceOperationError.Conflict, "slug_conflict");
        }

        var now = timeProvider.GetUtcNow();
        var service = new Service
        {
            Id = Guid.NewGuid(),
            DepartmentId = command.DepartmentId,
            Slug = slug,
            Title = title,
            Description = description,
            DisplayOrder = command.DisplayOrder,
            RowVersion = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        var draft = NewRevision(service.Id, title, description, actor, now);

        // The revision has a composite FK to the service and the service points back at the revision,
        // so the service is inserted first and the draft pointer is set in a second save.
        dbContext.Set<Service>().Add(service);
        dbContext.Set<ServiceRevision>().Add(draft);

        return await SaveAsync(
            async () =>
            {
                await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
                service.ActiveDraftRevisionId = draft.Id;
                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            },
            service.Id,
            cancellationToken);
    }

    public async Task<ServiceOperationResult<InternalServiceDetailDto>> SaveDraftAsync(
        Guid serviceId,
        SaveServiceDraftCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var title = command.Title?.Trim() ?? string.Empty;
        var description = command.Description?.Trim() ?? string.Empty;
        if (title.Length is 0 or > MaxTitleLength)
        {
            return Failure(ServiceOperationError.Validation, "invalid_title");
        }

        if (description.Length is 0 or > MaxDescriptionLength)
        {
            return Failure(ServiceOperationError.Validation, "invalid_description");
        }

        return await MutateAsync(
            serviceId,
            command.ExpectedVersion,
            requireNotArchived: true,
            (service, now) =>
            {
                var draft = NewRevision(service.Id, title, description, actor, now);
                dbContext.Set<ServiceRevision>().Add(draft);
                service.ActiveDraftRevisionId = draft.Id;
                return Accepted;
            },
            cancellationToken);
    }

    public Task<ServiceOperationResult<InternalServiceDetailDto>> PublishAsync(
        Guid serviceId,
        PublishServiceCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        return MutateAsync(
            serviceId,
            command.ExpectedVersion,
            requireNotArchived: true,
            async (service, now) =>
            {
                var revision = await dbContext.Set<ServiceRevision>()
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        candidate => candidate.Id == command.RevisionId && candidate.ServiceId == service.Id,
                        cancellationToken);
                if (revision is null)
                {
                    return new Rejection(ServiceOperationError.NotFound, "revision_not_found");
                }

                var publicationEvent = new ServicePublicationEvent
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
                dbContext.Set<ServicePublicationEvent>().Add(publicationEvent);

                service.PublishedRevisionId = revision.Id;
                service.PublishedEventId = publicationEvent.Id;
                service.IsPublished = true;
                service.Title = revision.Title;
                service.Description = revision.Description;
                return null;
            },
            cancellationToken);
    }

    public Task<ServiceOperationResult<InternalServiceDetailDto>> UnpublishAsync(
        Guid serviceId,
        UnpublishServiceCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        return MutateAsync(
            serviceId,
            command.ExpectedVersion,
            requireNotArchived: false,
            (service, _) =>
            {
                if (!service.IsPublished)
                {
                    return Reject(ServiceOperationError.Conflict, "not_published");
                }

                service.IsPublished = false;
                return Accepted;
            },
            cancellationToken);
    }

    public Task<ServiceOperationResult<InternalServiceDetailDto>> ArchiveAsync(
        Guid serviceId,
        ArchiveServiceCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        return MutateAsync(
            serviceId,
            command.ExpectedVersion,
            requireNotArchived: false,
            (service, _) =>
            {
                if (service.IsArchived)
                {
                    return Reject(ServiceOperationError.Conflict, "already_archived");
                }

                service.IsArchived = true;
                service.IsPublished = false;
                return Accepted;
            },
            cancellationToken);
    }

    public Task<ServiceOperationResult<InternalServiceDetailDto>> RestoreDraftAsync(
        Guid serviceId,
        RestoreServiceCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        return MutateAsync(
            serviceId,
            command.ExpectedVersion,
            requireNotArchived: false,
            async (service, now) =>
            {
                var source = await dbContext.Set<ServiceRevision>()
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        candidate => candidate.Id == command.RevisionId && candidate.ServiceId == service.Id,
                        cancellationToken);
                if (source is null)
                {
                    return new Rejection(ServiceOperationError.NotFound, "revision_not_found");
                }

                var draft = NewRevision(service.Id, source.Title, source.Description, actor, now);
                dbContext.Set<ServiceRevision>().Add(draft);
                service.ActiveDraftRevisionId = draft.Id;
                service.IsArchived = false;
                return null;
            },
            cancellationToken);
    }

    public async Task<ServiceOperationResult<InternalServiceCatalogDto>> GetCatalogAsync(
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        var catalog = await LoadCatalogAsync(departmentId, tracking: false, cancellationToken);
        return catalog is null
            ? CatalogFailure(ServiceOperationError.NotFound, "catalog_not_found")
            : ServiceOperationResult<InternalServiceCatalogDto>.Success(await ToCatalogDtoAsync(catalog, cancellationToken));
    }

    public async Task<ServiceOperationResult<InternalServiceCatalogDto>> SaveCatalogDraftAsync(
        Guid departmentId,
        SaveServiceCatalogDraftCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var serviceIds = command.ServiceIds ?? [];
        if (serviceIds.Distinct().Count() != serviceIds.Count || serviceIds.Count > MaxDisplayOrder)
        {
            return CatalogFailure(ServiceOperationError.Validation, "invalid_service_ids");
        }

        var departmentExists = await dbContext.Departments
            .AnyAsync(department => department.Id == departmentId, cancellationToken);
        if (!departmentExists)
        {
            return CatalogFailure(ServiceOperationError.NotFound, "department_not_found");
        }

        var matching = await dbContext.Set<Service>()
            .AsNoTracking()
            .Where(service => service.DepartmentId == departmentId && !service.IsArchived && serviceIds.Contains(service.Id))
            .Select(service => service.Id)
            .ToListAsync(cancellationToken);
        if (matching.Count != serviceIds.Count)
        {
            return CatalogFailure(ServiceOperationError.Validation, "unknown_or_archived_service");
        }

        var now = timeProvider.GetUtcNow();
        var catalog = await LoadCatalogAsync(departmentId, tracking: true, cancellationToken);
        if (catalog is null)
        {
            if (command.ExpectedVersion != 0)
            {
                return CatalogFailure(ServiceOperationError.Conflict, "version_conflict");
            }
        }
        else if (catalog.RowVersion != command.ExpectedVersion)
        {
            return CatalogFailure(ServiceOperationError.Conflict, "version_conflict");
        }
        else if (catalog.IsArchived)
        {
            return CatalogFailure(ServiceOperationError.Conflict, "catalog_archived");
        }

        try
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

            // A new catalog row is inserted first: the revision has a composite FK to it and the
            // catalog then points at the revision as its draft.
            if (catalog is null)
            {
                catalog = new ServiceCatalog
                {
                    Id = Guid.NewGuid(),
                    DepartmentId = departmentId,
                    RowVersion = 1,
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                dbContext.Set<ServiceCatalog>().Add(catalog);
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            var revision = new ServiceCatalogRevision
            {
                Id = Guid.NewGuid(),
                ServiceCatalogId = catalog.Id,
                DepartmentId = departmentId,
                SchemaVersion = SchemaVersion,
                ContentChecksum = ServiceContentChecksum.Compute(serviceIds),
                CreatedAt = now,
                CreatedByTenantId = InternalPublicationActor.LocalTenantId,
                CreatedByObjectId = actor.EmployeeId,
            };
            dbContext.Set<ServiceCatalogRevision>().Add(revision);
            for (var index = 0; index < serviceIds.Count; index++)
            {
                dbContext.Set<ServiceCatalogEntry>().Add(new ServiceCatalogEntry
                {
                    Id = Guid.NewGuid(),
                    ServiceCatalogRevisionId = revision.Id,
                    DepartmentId = departmentId,
                    ServiceId = serviceIds[index],
                    DisplayOrder = index,
                });
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            catalog.ActiveDraftRevisionId = revision.Id;
            catalog.RowVersion++;
            catalog.UpdatedAt = now;
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ChangeTracker.Clear();
            return CatalogFailure(ServiceOperationError.Conflict, "version_conflict");
        }
        catch (DbUpdateException)
        {
            dbContext.ChangeTracker.Clear();
            return CatalogFailure(ServiceOperationError.Conflict, "catalog_conflict");
        }

        dbContext.ChangeTracker.Clear();
        return await GetCatalogAsync(departmentId, cancellationToken);
    }

    public async Task<ServiceOperationResult<InternalServiceCatalogDto>> PublishCatalogAsync(
        Guid departmentId,
        PublishServiceCatalogCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var catalog = await LoadCatalogAsync(departmentId, tracking: true, cancellationToken);
        if (catalog is null)
        {
            return CatalogFailure(ServiceOperationError.NotFound, "catalog_not_found");
        }

        if (catalog.RowVersion != command.ExpectedVersion)
        {
            return CatalogFailure(ServiceOperationError.Conflict, "version_conflict");
        }

        if (catalog.IsArchived)
        {
            return CatalogFailure(ServiceOperationError.Conflict, "catalog_archived");
        }

        var revisionExists = await dbContext.Set<ServiceCatalogRevision>()
            .AnyAsync(
                revision => revision.Id == command.RevisionId && revision.ServiceCatalogId == catalog.Id,
                cancellationToken);
        if (!revisionExists)
        {
            return CatalogFailure(ServiceOperationError.NotFound, "revision_not_found");
        }

        var now = timeProvider.GetUtcNow();
        var publicationEvent = new ServiceCatalogPublicationEvent
        {
            Id = Guid.NewGuid(),
            ServiceCatalogId = catalog.Id,
            ServiceCatalogRevisionId = command.RevisionId,
            ActorKind = PublicationActorKinds.Human,
            EntraTenantId = InternalPublicationActor.LocalTenantId,
            ActorObjectId = actor.EmployeeId,
            CorrelationId = actor.CorrelationId,
            PublishedAt = now,
        };
        dbContext.Set<ServiceCatalogPublicationEvent>().Add(publicationEvent);
        catalog.PublishedRevisionId = command.RevisionId;
        catalog.PublishedEventId = publicationEvent.Id;
        catalog.RowVersion++;
        catalog.UpdatedAt = now;

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return CatalogFailure(ServiceOperationError.Conflict, "version_conflict");
        }
        catch (DbUpdateException)
        {
            return CatalogFailure(ServiceOperationError.Conflict, "catalog_conflict");
        }

        dbContext.ChangeTracker.Clear();
        return await GetCatalogAsync(departmentId, cancellationToken);
    }

    private readonly record struct Rejection(ServiceOperationError Error, string Code);

    private static readonly Task<Rejection?> Accepted = Task.FromResult<Rejection?>(null);

    private static Task<Rejection?> Reject(ServiceOperationError error, string code) =>
        Task.FromResult<Rejection?>(new Rejection(error, code));

    /// <summary>
    /// Loads a tracked service, checks the expected row version, applies <paramref name="mutate"/>
    /// (which may reject the change) and saves with a bumped row version.
    /// </summary>
    private async Task<ServiceOperationResult<InternalServiceDetailDto>> MutateAsync(
        Guid serviceId,
        long expectedVersion,
        bool requireNotArchived,
        Func<Service, DateTimeOffset, Task<Rejection?>> mutate,
        CancellationToken cancellationToken)
    {
        var service = await LoadServiceAsync(serviceId, tracking: true, cancellationToken);
        if (service is null)
        {
            return Failure(ServiceOperationError.NotFound, "service_not_found");
        }

        if (service.RowVersion != expectedVersion)
        {
            return Failure(ServiceOperationError.Conflict, "version_conflict");
        }

        if (requireNotArchived && service.IsArchived)
        {
            return Failure(ServiceOperationError.Conflict, "service_archived");
        }

        var now = timeProvider.GetUtcNow();
        if (await mutate(service, now) is { } rejection)
        {
            dbContext.ChangeTracker.Clear();
            return Failure(rejection.Error, rejection.Code);
        }

        service.RowVersion++;
        service.UpdatedAt = now;

        return await SaveAsync(
            () => dbContext.SaveChangesAsync(cancellationToken),
            serviceId,
            cancellationToken);
    }

    private async Task<ServiceOperationResult<InternalServiceDetailDto>> SaveAsync(
        Func<Task> save,
        Guid serviceId,
        CancellationToken cancellationToken)
    {
        try
        {
            await save();
        }
        catch (DbUpdateConcurrencyException)
        {
            dbContext.ChangeTracker.Clear();
            return Failure(ServiceOperationError.Conflict, "version_conflict");
        }
        catch (DbUpdateException)
        {
            dbContext.ChangeTracker.Clear();
            return Failure(ServiceOperationError.Conflict, "service_conflict");
        }

        dbContext.ChangeTracker.Clear();
        return await GetAsync(serviceId, cancellationToken);
    }

    private Task<Service?> LoadServiceAsync(Guid serviceId, bool tracking, CancellationToken cancellationToken)
    {
        var query = dbContext.Set<Service>()
            .Include(service => service.ActiveDraftRevision)
            .Include(service => service.PublishedRevision)
            .AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.SingleOrDefaultAsync(service => service.Id == serviceId, cancellationToken);
    }

    private Task<ServiceCatalog?> LoadCatalogAsync(Guid departmentId, bool tracking, CancellationToken cancellationToken)
    {
        var query = dbContext.Set<ServiceCatalog>().AsQueryable();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return query.SingleOrDefaultAsync(catalog => catalog.DepartmentId == departmentId, cancellationToken);
    }

    private async Task<InternalServiceCatalogDto> ToCatalogDtoAsync(ServiceCatalog catalog, CancellationToken cancellationToken)
    {
        var revisionIds = new[] { catalog.ActiveDraftRevisionId, catalog.PublishedRevisionId }
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();
        var revisions = await dbContext.Set<ServiceCatalogRevision>()
            .AsNoTracking()
            .Where(revision => revisionIds.Contains(revision.Id))
            .ToListAsync(cancellationToken);
        var entries = await dbContext.Set<ServiceCatalogEntry>()
            .AsNoTracking()
            .Where(entry => revisionIds.Contains(entry.ServiceCatalogRevisionId))
            .OrderBy(entry => entry.DisplayOrder)
            .ToListAsync(cancellationToken);

        InternalServiceCatalogRevisionDto? Map(Guid? revisionId)
        {
            var revision = revisions.SingleOrDefault(candidate => candidate.Id == revisionId);
            return revision is null
                ? null
                : new InternalServiceCatalogRevisionDto(
                    revision.Id,
                    entries
                        .Where(entry => entry.ServiceCatalogRevisionId == revision.Id)
                        .Select(entry => new InternalServiceCatalogEntryDto(entry.ServiceId, entry.DisplayOrder))
                        .ToList(),
                    revision.CreatedAt,
                    revision.CreatedByObjectId);
        }

        return new InternalServiceCatalogDto(
            catalog.Id,
            catalog.DepartmentId,
            catalog.RowVersion,
            catalog.IsArchived,
            Map(catalog.ActiveDraftRevisionId),
            Map(catalog.PublishedRevisionId),
            catalog.CreatedAt,
            catalog.UpdatedAt);
    }

    private static InternalServiceDetailDto ToDetail(Service service) =>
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
            ToRevisionDto(service.ActiveDraftRevision),
            ToRevisionDto(service.PublishedRevision),
            service.CreatedAt,
            service.UpdatedAt);

    private static InternalServiceRevisionDto? ToRevisionDto(ServiceRevision? revision) =>
        revision is null
            ? null
            : new InternalServiceRevisionDto(
                revision.Id,
                revision.Title,
                revision.Description,
                revision.CreatedAt,
                revision.CreatedByObjectId);

    private static ServiceRevision NewRevision(
        Guid serviceId,
        string title,
        string description,
        ServiceActor actor,
        DateTimeOffset now) =>
        new()
        {
            Id = Guid.NewGuid(),
            ServiceId = serviceId,
            SchemaVersion = SchemaVersion,
            ContentChecksum = ServiceContentChecksum.Compute(title, description),
            Title = title,
            Description = description,
            CreatedAt = now,
            CreatedByTenantId = InternalPublicationActor.LocalTenantId,
            CreatedByObjectId = actor.EmployeeId,
        };

    private static ServiceOperationResult<InternalServiceDetailDto> Failure(ServiceOperationError error, string code) =>
        ServiceOperationResult<InternalServiceDetailDto>.Failure(error, code);

    private static ServiceOperationResult<InternalServiceCatalogDto> CatalogFailure(ServiceOperationError error, string code) =>
        ServiceOperationResult<InternalServiceCatalogDto>.Failure(error, code);

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex SlugPattern();
}
