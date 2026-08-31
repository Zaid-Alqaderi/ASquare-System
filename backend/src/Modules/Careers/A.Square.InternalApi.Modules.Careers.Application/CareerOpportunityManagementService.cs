using System.Text.Json;
using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalApi.Modules.Careers.Application;

public sealed class CareerOpportunityManagementService : ICareerOpportunityManagementService
{
    private readonly PublicWebsiteDbContext _dbContext;

    public CareerOpportunityManagementService(PublicWebsiteDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityPageDto>> ListAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var totalCount = await _dbContext.Set<CareerOpportunity>().CountAsync(cancellationToken);

        var query = _dbContext.Set<CareerOpportunity>()
            .AsNoTracking()
            .OrderBy(x => x.DisplayOrder)
            .ThenByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize);

        var entities = await query.ToListAsync(cancellationToken);

        var items = entities.Select(x => new InternalCareerOpportunityListItemDto(
            x.Id,
            x.DepartmentId,
            x.Title,
            x.Slug,
            x.EngagementType,
            x.Status,
            x.CreatedAt,
            x.UpdatedAt,
            x.Version)).ToList();

        return CareerOpportunityOperationResult<InternalCareerOpportunityPageDto>.Success(
            new InternalCareerOpportunityPageDto(items, page, pageSize, totalCount));
    }

    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> GetAsync(
        Guid opportunityId,
        CancellationToken cancellationToken)
    {
        var opportunity = await _dbContext.Set<CareerOpportunity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == opportunityId, cancellationToken);

        if (opportunity is null)
        {
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.NotFound, "OpportunityNotFound");
        }

        return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Success(
            MapToDto(opportunity));
    }

    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> CreateAsync(
        CreateCareerOpportunityCommand command,
        CareerOpportunityActorContext actor,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Title) || string.IsNullOrWhiteSpace(command.Slug) || string.IsNullOrWhiteSpace(command.EngagementType))
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(CareerOpportunityOperationError.Validation, "RequiredFieldsMissing");

        var opportunity = new CareerOpportunity
        {
            Id = Guid.NewGuid(),
            DepartmentId = command.DepartmentId,
            Title = command.Title,
            Slug = command.Slug,
            Summary = command.Summary,
            Description = command.Description,
            EngagementType = command.EngagementType,
            Status = CareerOpportunityStatuses.Draft,
            Deadline = command.Deadline,
            DisplayOrder = command.DisplayOrder,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        _dbContext.Set<CareerOpportunity>().Add(opportunity);

        AppendAudit(opportunity, "Create", actor);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Usually we catch unique constraint for Slug here
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.Conflict, "SlugConflict");
        }

        return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Success(
            MapToDto(opportunity));
    }

    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> UpdateAsync(
        Guid opportunityId,
        UpdateCareerOpportunityCommand command,
        CareerOpportunityActorContext actor,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Title) || string.IsNullOrWhiteSpace(command.Slug) || string.IsNullOrWhiteSpace(command.EngagementType))
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(CareerOpportunityOperationError.Validation, "RequiredFieldsMissing");

        var opportunity = await _dbContext.Set<CareerOpportunity>()
            .FirstOrDefaultAsync(x => x.Id == opportunityId, cancellationToken);

        if (opportunity is null)
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.NotFound, "OpportunityNotFound");

        if (opportunity.Version != command.ExpectedVersion)
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.Conflict, "ConcurrencyConflict");

        opportunity.DepartmentId = command.DepartmentId;
        opportunity.Title = command.Title;
        opportunity.Slug = command.Slug;
        opportunity.Summary = command.Summary;
        opportunity.Description = command.Description;
        opportunity.EngagementType = command.EngagementType;
        opportunity.Deadline = command.Deadline;
        opportunity.DisplayOrder = command.DisplayOrder;
        opportunity.UpdatedAt = DateTimeOffset.UtcNow;

        AppendAudit(opportunity, "Update", actor);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.Conflict, "ConcurrencyConflict");
        }

        return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Success(
            MapToDto(opportunity));
    }

    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> OpenAsync(
        Guid opportunityId,
        OpenCareerOpportunityCommand command,
        CareerOpportunityActorContext actor,
        CancellationToken cancellationToken)
    {
        var opportunity = await _dbContext.Set<CareerOpportunity>()
            .FirstOrDefaultAsync(x => x.Id == opportunityId, cancellationToken);

        if (opportunity is null)
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.NotFound, "OpportunityNotFound");

        if (opportunity.Version != command.ExpectedVersion)
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.Conflict, "ConcurrencyConflict");

        if (opportunity.Status != CareerOpportunityStatuses.Draft && opportunity.Status != CareerOpportunityStatuses.Closed)
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.Validation, "InvalidStatusTransition");

        opportunity.Status = CareerOpportunityStatuses.Open;
        opportunity.PublishedAt ??= DateTimeOffset.UtcNow;
        opportunity.UpdatedAt = DateTimeOffset.UtcNow;

        AppendAudit(opportunity, "Open", actor);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.Conflict, "ConcurrencyConflict");
        }

        return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Success(
            MapToDto(opportunity));
    }

    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> CloseAsync(
        Guid opportunityId,
        CloseCareerOpportunityCommand command,
        CareerOpportunityActorContext actor,
        CancellationToken cancellationToken)
    {
        var opportunity = await _dbContext.Set<CareerOpportunity>()
            .FirstOrDefaultAsync(x => x.Id == opportunityId, cancellationToken);

        if (opportunity is null)
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.NotFound, "OpportunityNotFound");

        if (opportunity.Version != command.ExpectedVersion)
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.Conflict, "ConcurrencyConflict");

        if (opportunity.Status != CareerOpportunityStatuses.Open)
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.Validation, "InvalidStatusTransition");

        opportunity.Status = CareerOpportunityStatuses.Closed;
        opportunity.UpdatedAt = DateTimeOffset.UtcNow;

        AppendAudit(opportunity, "Close", actor);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.Conflict, "ConcurrencyConflict");
        }

        return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Success(
            MapToDto(opportunity));
    }

    public async Task<CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>> ArchiveAsync(
        Guid opportunityId,
        ArchiveCareerOpportunityCommand command,
        CareerOpportunityActorContext actor,
        CancellationToken cancellationToken)
    {
        var opportunity = await _dbContext.Set<CareerOpportunity>()
            .FirstOrDefaultAsync(x => x.Id == opportunityId, cancellationToken);

        if (opportunity is null)
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.NotFound, "OpportunityNotFound");

        if (opportunity.Version != command.ExpectedVersion)
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.Conflict, "ConcurrencyConflict");

        if (opportunity.Status == CareerOpportunityStatuses.Archived)
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.Validation, "InvalidStatusTransition");

        opportunity.Status = CareerOpportunityStatuses.Archived;
        opportunity.UpdatedAt = DateTimeOffset.UtcNow;

        AppendAudit(opportunity, "Archive", actor);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Failure(
                CareerOpportunityOperationError.Conflict, "ConcurrencyConflict");
        }

        return CareerOpportunityOperationResult<InternalCareerOpportunityDetailDto>.Success(
            MapToDto(opportunity));
    }

    private void AppendAudit(CareerOpportunity opportunity, string action, CareerOpportunityActorContext actor)
    {
        var payload = JsonSerializer.Serialize(new
        {
            opportunity.DepartmentId,
            opportunity.Title,
            opportunity.Slug,
            opportunity.Summary,
            opportunity.Description,
            opportunity.EngagementType,
            opportunity.Status,
            opportunity.Deadline,
            opportunity.DisplayOrder,
            opportunity.PublishedAt
        });

        var audit = new CareerOpportunityAudit
        {
            Id = Guid.NewGuid(),
            CareerOpportunityId = opportunity.Id,
            ActorSubject = actor.Subject,
            ActorName = actor.Name,
            Action = action,
            SnapshotPayload = payload,
            OccurredAt = DateTimeOffset.UtcNow,
            CorrelationId = actor.CorrelationId
        };

        _dbContext.Set<CareerOpportunityAudit>().Add(audit);
    }

    private static InternalCareerOpportunityDetailDto MapToDto(CareerOpportunity opportunity)
    {
        return new InternalCareerOpportunityDetailDto(
            opportunity.Id,
            opportunity.DepartmentId,
            opportunity.Title,
            opportunity.Slug,
            opportunity.Summary,
            opportunity.Description,
            opportunity.EngagementType,
            opportunity.Status,
            opportunity.PublishedAt,
            opportunity.Deadline,
            opportunity.DisplayOrder,
            opportunity.CreatedAt,
            opportunity.UpdatedAt,
            opportunity.Version);
    }
}
