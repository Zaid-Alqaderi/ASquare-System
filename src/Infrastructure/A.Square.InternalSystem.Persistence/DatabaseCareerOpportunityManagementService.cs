using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Careers.Application;
using A.Square.InternalSystem.Careers.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseCareerOpportunityManagementService(
    InternalSystemDbContext database,
    ISharedAuditEventWriter auditWriter,
    TimeProvider timeProvider) : ICareerOpportunityManagementService
{
    public async Task<CareerManagementCapabilitiesDto> GetCapabilitiesAsync(
        CurrentEmployeeAuthorizationContext caller,
        CancellationToken cancellationToken = default)
    {
        if (!CareerOpportunityAuthorization.IsActive(caller))
        {
            return new CareerManagementCapabilitiesDto(false, false, []);
        }

        var canManageAll = CareerOpportunityAuthorization.CanManageAllDepartments(caller);
        var manageableDepartmentIds = canManageAll
            ? null
            : caller.Roles
                .Where(role =>
                    string.Equals(role.RoleCode, "HeadOfDepartment", StringComparison.Ordinal) &&
                    role.ScopeDepartmentId is not null &&
                    role.ScopeDepartmentId == caller.ActiveDepartmentId)
                .Select(role => role.ScopeDepartmentId!.Value)
                .Distinct()
                .ToArray();

        if (!canManageAll && manageableDepartmentIds!.Length == 0)
        {
            return new CareerManagementCapabilitiesDto(false, false, []);
        }

        var query = database.Set<DepartmentPageContent>()
            .AsNoTracking()
            .Where(department =>
                !department.IsArchived &&
                department.IsPublished &&
                department.PublishedRevisionId != null &&
                department.PublishedRevision != null);

        if (manageableDepartmentIds is not null)
        {
            query = query.Where(department =>
                manageableDepartmentIds.Contains(department.OrganizationDepartmentId));
        }

        var departments = await query
            .OrderBy(department => department.DisplayOrder)
            .ThenBy(department => department.Slug)
            .Select(department => new CareerDepartmentOptionDto(
                department.OrganizationDepartmentId,
                department.PublishedRevision!.Name))
            .ToListAsync(cancellationToken);

        return new CareerManagementCapabilitiesDto(
            departments.Count > 0,
            canManageAll,
            departments);
    }

    public async Task<CareerOpportunityCreateResult> CreatePublishedAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid correlationId,
        CreatePublishedCareerOpportunityDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (!CareerOpportunityAuthorization.CanManageDepartment(caller, document.DepartmentId))
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    correlationId,
                    caller.EmployeeId,
                    CareerOpportunityAuditCodes.ModuleCode,
                    CareerOpportunityAuditCodes.CareerOpportunityCreateDenied,
                    CareerOpportunityAuditCodes.ResourceType,
                    ResourceId: null,
                    SharedAuditOutcomes.Denied,
                    BeforeSnapshot: null,
                    AfterSnapshot: null,
                    SnapshotSchemaVersion: null,
                    timeProvider.GetUtcNow()),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new CareerOpportunityCreateResult.Denied();
        }

        var now = timeProvider.GetUtcNow();
        if (!CareerOpportunityInputValidation.TryNormalize(document, now, out var normalized, out var error))
        {
            return new CareerOpportunityCreateResult.ValidationFailed(error);
        }

        var input = normalized!;

        var departmentName = await database.Set<DepartmentPageContent>()
            .AsNoTracking()
            .Where(department =>
                department.OrganizationDepartmentId == input.DepartmentId &&
                !department.IsArchived &&
                department.IsPublished &&
                department.PublishedRevisionId != null &&
                department.PublishedRevision != null)
            .Select(department => department.PublishedRevision!.Name)
            .SingleOrDefaultAsync(cancellationToken);
        if (departmentName is null)
        {
            return new CareerOpportunityCreateResult.DepartmentUnavailable();
        }

        if (await database.Set<CareerOpportunity>()
            .AsNoTracking()
            .AnyAsync(opportunity => opportunity.Slug == input.Slug, cancellationToken))
        {
            return new CareerOpportunityCreateResult.SlugConflict();
        }

        var opportunityId = Guid.NewGuid();
        var opportunity = new CareerOpportunity
        {
            Id = opportunityId,
            DepartmentId = input.DepartmentId,
            Title = input.Title,
            Slug = input.Slug,
            Summary = input.Summary,
            Description = input.Description,
            EngagementType = input.EngagementType,
            Status = CareerOpportunityStatuses.Open,
            PublishedAt = now,
            Deadline = input.Deadline,
            DisplayOrder = input.DisplayOrder,
            CreatedAt = now,
            UpdatedAt = now,
        };
        database.Set<CareerOpportunity>().Add(opportunity);

        var skills = input.Skills
            .Select((skill, index) => new OpportunitySkill
            {
                Id = Guid.NewGuid(),
                OpportunityId = opportunityId,
                SkillName = skill,
                DisplayOrder = index,
            })
            .ToArray();
        database.Set<OpportunitySkill>().AddRange(skills);

        using var afterSnapshot = JsonSerializer.SerializeToDocument(new
        {
            id = opportunity.Id,
            department_id = opportunity.DepartmentId,
            status = opportunity.Status,
            display_order = opportunity.DisplayOrder,
            skill_count = input.Skills.Count,
            has_deadline = opportunity.Deadline is not null,
        });
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                caller.EmployeeId,
                CareerOpportunityAuditCodes.ModuleCode,
                CareerOpportunityAuditCodes.CareerOpportunityPublished,
                CareerOpportunityAuditCodes.ResourceType,
                opportunityId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                afterSnapshot,
                CareerOpportunityAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ix_career_opportunities_slug",
            })
        {
            return new CareerOpportunityCreateResult.SlugConflict();
        }

        return new CareerOpportunityCreateResult.Success(
            new PublishedCareerOpportunityDto(
                opportunity.Id,
                opportunity.DepartmentId,
                departmentName,
                opportunity.Title,
                opportunity.Slug,
                opportunity.Summary,
                opportunity.Description,
                opportunity.EngagementType,
                now,
                opportunity.Deadline,
                opportunity.DisplayOrder,
                input.Skills));
    }

    public async Task<CareerOpportunityGetResult> GetByIdAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid opportunityId,
        CancellationToken cancellationToken = default)
    {
        var opportunity = await database.Set<CareerOpportunity>()
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == opportunityId, cancellationToken);
        if (opportunity is null)
        {
            return new CareerOpportunityGetResult.NotFound();
        }

        var canManage = CareerOpportunityAuthorization.CanManageDepartment(caller, opportunity.DepartmentId);
        if (opportunity.Status != CareerOpportunityStatuses.Open && !canManage)
        {
            return new CareerOpportunityGetResult.NotFound();
        }

        var detail = await LoadDetailAsync(opportunity, canManage, cancellationToken);
        return detail is null
            ? new CareerOpportunityGetResult.NotFound()
            : new CareerOpportunityGetResult.Success(detail);
    }

    public async Task<CareerOpportunityUpdateResult> UpdateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid opportunityId,
        UpdatePublishedCareerOpportunityDocument document,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);

        var opportunity = await database.Set<CareerOpportunity>()
            .SingleOrDefaultAsync(entity => entity.Id == opportunityId, cancellationToken);
        if (opportunity is null)
        {
            return new CareerOpportunityUpdateResult.NotFound();
        }

        if (!CareerOpportunityAuthorization.CanManageDepartment(caller, opportunity.DepartmentId))
        {
            await AppendDeniedAsync(
                caller.EmployeeId,
                CareerOpportunityAuditCodes.CareerOpportunityUpdateDenied,
                opportunityId,
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new CareerOpportunityUpdateResult.Denied();
        }

        if (opportunity.RowVersion != document.RowVersion)
        {
            return new CareerOpportunityUpdateResult.ConcurrencyConflict();
        }

        var now = timeProvider.GetUtcNow();
        if (!CareerOpportunityInputValidation.TryNormalizeUpdate(document, now, out var normalized, out var error))
        {
            return new CareerOpportunityUpdateResult.ValidationFailed(error);
        }

        var input = normalized!;

        if (!string.Equals(opportunity.Slug, input.Slug, StringComparison.Ordinal) &&
            await database.Set<CareerOpportunity>()
                .AsNoTracking()
                .AnyAsync(entity => entity.Slug == input.Slug && entity.Id != opportunityId, cancellationToken))
        {
            return new CareerOpportunityUpdateResult.SlugConflict();
        }

        using var beforeSnapshot = JsonSerializer.SerializeToDocument(new
        {
            id = opportunity.Id,
            status = opportunity.Status,
            display_order = opportunity.DisplayOrder,
        });

        opportunity.Title = input.Title;
        opportunity.Slug = input.Slug;
        opportunity.Summary = input.Summary;
        opportunity.Description = input.Description;
        opportunity.EngagementType = input.EngagementType;
        opportunity.Deadline = input.Deadline;
        opportunity.DisplayOrder = input.DisplayOrder;
        opportunity.UpdatedAt = now;

        var skills = await database.Set<OpportunitySkill>()
            .Where(skill => skill.OpportunityId == opportunityId)
            .ToListAsync(cancellationToken);
        database.Set<OpportunitySkill>().RemoveRange(skills);
        database.Set<OpportunitySkill>().AddRange(
            input.Skills.Select((skill, index) => new OpportunitySkill
            {
                Id = Guid.NewGuid(),
                OpportunityId = opportunityId,
                SkillName = skill,
                DisplayOrder = index,
            }));

        using var afterSnapshot = JsonSerializer.SerializeToDocument(new
        {
            id = opportunity.Id,
            status = opportunity.Status,
            display_order = opportunity.DisplayOrder,
            skill_count = input.Skills.Count,
        });
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                caller.EmployeeId,
                CareerOpportunityAuditCodes.ModuleCode,
                CareerOpportunityAuditCodes.CareerOpportunityUpdated,
                CareerOpportunityAuditCodes.ResourceType,
                opportunityId,
                SharedAuditOutcomes.Succeeded,
                beforeSnapshot,
                afterSnapshot,
                CareerOpportunityAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ix_career_opportunities_slug",
            })
        {
            return new CareerOpportunityUpdateResult.SlugConflict();
        }
        catch (DbUpdateConcurrencyException)
        {
            return new CareerOpportunityUpdateResult.ConcurrencyConflict();
        }

        var detail = await LoadDetailAsync(opportunity, canManage: true, cancellationToken);
        return detail is null
            ? new CareerOpportunityUpdateResult.ValidationFailed("Updated opportunity could not be loaded.")
            : new CareerOpportunityUpdateResult.Success(detail);
    }

    public async Task<CareerOpportunityLifecycleResult> ArchiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid opportunityId,
        Guid expectedRowVersion,
        CancellationToken cancellationToken = default)
    {
        var opportunity = await database.Set<CareerOpportunity>()
            .SingleOrDefaultAsync(entity => entity.Id == opportunityId, cancellationToken);
        if (opportunity is null)
        {
            return new CareerOpportunityLifecycleResult.NotFound();
        }

        if (!CareerOpportunityAuthorization.CanManageDepartment(caller, opportunity.DepartmentId))
        {
            await AppendDeniedAsync(
                caller.EmployeeId,
                CareerOpportunityAuditCodes.CareerOpportunityArchiveDenied,
                opportunityId,
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
            return new CareerOpportunityLifecycleResult.Denied();
        }

        if (opportunity.Status == CareerOpportunityStatuses.Archived)
        {
            var unchanged = await LoadDetailAsync(opportunity, canManage: true, cancellationToken);
            return unchanged is null
                ? new CareerOpportunityLifecycleResult.NotFound()
                : new CareerOpportunityLifecycleResult.NoOp(unchanged);
        }

        if (opportunity.RowVersion != expectedRowVersion)
        {
            return new CareerOpportunityLifecycleResult.ConcurrencyConflict();
        }

        var now = timeProvider.GetUtcNow();
        using var beforeSnapshot = JsonSerializer.SerializeToDocument(new
        {
            id = opportunity.Id,
            status = opportunity.Status,
        });

        opportunity.Status = CareerOpportunityStatuses.Archived;
        opportunity.UpdatedAt = now;

        using var afterSnapshot = JsonSerializer.SerializeToDocument(new
        {
            id = opportunity.Id,
            status = opportunity.Status,
        });
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                caller.EmployeeId,
                CareerOpportunityAuditCodes.ModuleCode,
                CareerOpportunityAuditCodes.CareerOpportunityArchived,
                CareerOpportunityAuditCodes.ResourceType,
                opportunityId,
                SharedAuditOutcomes.Succeeded,
                beforeSnapshot,
                afterSnapshot,
                CareerOpportunityAuditCodes.SnapshotSchemaVersion,
                now),
            cancellationToken);

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new CareerOpportunityLifecycleResult.ConcurrencyConflict();
        }

        var detail = await LoadDetailAsync(opportunity, canManage: true, cancellationToken);
        return detail is null
            ? new CareerOpportunityLifecycleResult.NotFound()
            : new CareerOpportunityLifecycleResult.Success(detail);
    }

    private async Task<CareerOpportunityManagementDetailDto?> LoadDetailAsync(
        CareerOpportunity opportunity,
        bool canManage,
        CancellationToken cancellationToken)
    {
        var departmentName = await database.Set<Department>()
            .AsNoTracking()
            .Where(department => department.Id == opportunity.DepartmentId)
            .Select(department => department.DisplayName)
            .FirstOrDefaultAsync(cancellationToken);
        if (departmentName is null)
        {
            return null;
        }

        var skills = await database.Set<OpportunitySkill>()
            .AsNoTracking()
            .Where(skill => skill.OpportunityId == opportunity.Id)
            .OrderBy(skill => skill.DisplayOrder)
            .Select(skill => skill.SkillName)
            .ToListAsync(cancellationToken);

        return new CareerOpportunityManagementDetailDto(
            opportunity.Id,
            opportunity.DepartmentId,
            departmentName,
            opportunity.Title,
            opportunity.Slug,
            opportunity.Summary,
            opportunity.Description,
            opportunity.EngagementType,
            opportunity.Status,
            opportunity.PublishedAt,
            opportunity.Deadline,
            opportunity.DisplayOrder,
            skills,
            opportunity.RowVersion,
            canManage);
    }

    private async Task AppendDeniedAsync(
        Guid actorEmployeeId,
        string actionCode,
        Guid resourceId,
        CancellationToken cancellationToken)
    {
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actorEmployeeId,
                CareerOpportunityAuditCodes.ModuleCode,
                actionCode,
                CareerOpportunityAuditCodes.ResourceType,
                resourceId,
                SharedAuditOutcomes.Denied,
                BeforeSnapshot: null,
                AfterSnapshot: null,
                SnapshotSchemaVersion: null,
                timeProvider.GetUtcNow()),
            cancellationToken);
    }
}
