using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.MeetingDetails.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseMeetingDetailsQueryService(
    InternalSystemDbContext database,
    ICurrentEmployeeContextResolver employeeResolver,
    IExternalRequestIdentityAccessor identityAccessor,
    ICalendarMeetingDetailsParentAccess parentAccess) : IMeetingDetailsQueryService
{
    public async Task<MeetingDetailsGetResult> GetAsync(
        Guid calendarEntryId,
        CancellationToken cancellationToken = default)
    {
        var caller = await ResolveActiveCallerAsync(cancellationToken);
        if (caller is null)
        {
            // Host/API already enforce active caller; defensive.
            return new MeetingDetailsGetResult.NotFound();
        }

        var parent = await parentAccess.GetVisibleParentAsync(calendarEntryId, caller, cancellationToken);
        if (parent is null)
        {
            return new MeetingDetailsGetResult.NotFound();
        }

        if (!MeetingDetailsAuthorization.IsEligible(parent.EntryType))
        {
            return new MeetingDetailsGetResult.Conflict(MeetingDetailsAggregateValidation.ParentIneligibleDetail);
        }

        var aggregate = await MeetingDetailsMapping.LoadActiveAggregateAsync(
            database,
            calendarEntryId,
            parent,
            cancellationToken);
        return aggregate is null
            ? new MeetingDetailsGetResult.NotFound()
            : new MeetingDetailsGetResult.Success(aggregate);
    }

    private async Task<CurrentEmployeeAuthorizationContext?> ResolveActiveCallerAsync(
        CancellationToken cancellationToken)
    {
        var identity = await identityAccessor.ReadAsync(cancellationToken);
        if (!identity.IsAuthenticated)
        {
            return null;
        }

        var context = await employeeResolver.ResolveAsync(identity, cancellationToken);
        if (context is null ||
            !string.Equals(context.EmploymentStatus, "Active", StringComparison.Ordinal))
        {
            return null;
        }

        return context;
    }
}

internal static class MeetingDetailsMapping
{
    public static async Task<MeetingDetailsResponseDto?> LoadActiveAggregateAsync(
        InternalSystemDbContext database,
        Guid calendarEntryId,
        CalendarMeetingDetailsParentDto parent,
        CancellationToken cancellationToken)
    {
        var details = await database.MeetingDetails
            .AsNoTracking()
            .SingleOrDefaultAsync(row => row.CalendarEntryId == calendarEntryId, cancellationToken);
        if (details is null)
        {
            return null;
        }

        var notes = await database.MeetingNotes
            .AsNoTracking()
            .Where(row => row.MeetingDetailsId == details.Id && row.RemovedAt == null)
            .OrderBy(row => row.DisplayOrder)
            .Select(row => new MeetingNoteDto(row.Id, row.Content, row.AuthorEmployeeId, row.CreatedAt))
            .ToListAsync(cancellationToken);

        var discussion = await database.MeetingDiscussionPoints
            .AsNoTracking()
            .Where(row => row.MeetingDetailsId == details.Id && row.RemovedAt == null)
            .OrderBy(row => row.DisplayOrder)
            .Select(row => new MeetingDiscussionPointDto(row.Id, row.Content, row.AuthorEmployeeId, row.CreatedAt))
            .ToListAsync(cancellationToken);

        var decisions = await database.MeetingDecisions
            .AsNoTracking()
            .Where(row => row.MeetingDetailsId == details.Id && row.RemovedAt == null)
            .OrderBy(row => row.DisplayOrder)
            .Select(row => new MeetingDecisionDto(row.Id, row.Content, row.AuthorEmployeeId, row.CreatedAt))
            .ToListAsync(cancellationToken);

        var actionItems = await database.MeetingActionItems
            .AsNoTracking()
            .Where(row => row.MeetingDetailsId == details.Id && row.RemovedAt == null)
            .OrderBy(row => row.DisplayOrder)
            .Select(row => new MeetingActionItemDto(
                row.Id,
                row.Description,
                row.OwnerEmployeeId,
                row.DueDate,
                row.AuthorEmployeeId,
                row.CreatedAt))
            .ToListAsync(cancellationToken);

        return new MeetingDetailsResponseDto(
            details.CalendarEntryId,
            details.Id,
            notes,
            discussion,
            decisions,
            actionItems,
            details.CreatedAt,
            details.UpdatedAt,
            MeetingDetailsParentMapper.ToHttpParent(parent));
    }
}
