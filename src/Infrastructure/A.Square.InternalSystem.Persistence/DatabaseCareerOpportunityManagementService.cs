using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Careers.Application;
using A.Square.InternalSystem.Careers.Domain;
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
    private const string ModuleCode = "Careers";
    private const string ResourceType = "CareerOpportunity";
    private const int SnapshotSchemaVersion = 1;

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
                    ModuleCode,
                    "CareerOpportunityCreateDenied",
                    ResourceType,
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
            Skills = input.Skills,
        });
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                correlationId,
                caller.EmployeeId,
                ModuleCode,
                "CareerOpportunityPublished",
                ResourceType,
                opportunityId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                afterSnapshot,
                SnapshotSchemaVersion,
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
}
