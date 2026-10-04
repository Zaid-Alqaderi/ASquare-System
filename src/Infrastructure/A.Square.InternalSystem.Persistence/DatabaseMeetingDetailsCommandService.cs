using System.Data;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.MeetingDetails.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Every meeting-details child row is appended, never replaced: two participants adding a note at the same time
/// both keep their contribution. The only thing that can race is the very first add for a meeting (creating the
/// shared header row), and that race is closed by the exclusive row lock <see cref="BeginMutationAsync"/> takes on
/// the parent calendar entry, which serializes concurrent mutations against the same meeting.
/// </summary>
public sealed class DatabaseMeetingDetailsCommandService(
    InternalSystemDbContext database,
    ICurrentEmployeeContextResolver employeeResolver,
    IExternalRequestIdentityAccessor identityAccessor,
    ICalendarMeetingDetailsParentAccess parentAccess,
    ISharedAuditEventWriter auditWriter,
    TimeProvider timeProvider) : IMeetingDetailsCommandService
{
    public async Task<MeetingDetailsMutationGateResult> BeginMutationAsync(
        Guid actorEmployeeId,
        Guid calendarEntryId,
        CancellationToken cancellationToken = default)
    {
        var caller = await ResolveActiveCallerAsync(actorEmployeeId, cancellationToken);
        if (caller is null)
        {
            return new MeetingDetailsMutationGateResult.NotFound();
        }

        if (database.Database.CurrentTransaction is not null)
        {
            await database.Database.CurrentTransaction.DisposeAsync();
        }

        await database.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            var parent = await parentAccess.LockVisibleParentForMutationAsync(
                calendarEntryId,
                caller,
                cancellationToken);
            if (parent is null)
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsMutationGateResult.NotFound();
            }

            if (!MeetingDetailsAuthorization.IsEligible(parent.EntryType))
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsMutationGateResult.Ineligible();
            }

            if (!MeetingDetailsAuthorization.CanManage(caller, parent.EntryType, parent.CallerIsParticipant))
            {
                await RollbackCurrentAsync(cancellationToken);
                await RecordManageDeniedAsync(actorEmployeeId, calendarEntryId, cancellationToken);
                return new MeetingDetailsMutationGateResult.Denied();
            }

            if (!string.Equals(parent.Status, CalendarEntryStatuses.Scheduled, StringComparison.Ordinal))
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsMutationGateResult.NotScheduled();
            }

            return new MeetingDetailsMutationGateResult.Proceed(parent);
        }
        catch
        {
            await RollbackCurrentAsync(cancellationToken);
            throw;
        }
    }

    public async Task AbortMutationAsync(CancellationToken cancellationToken = default) =>
        await RollbackCurrentAsync(cancellationToken);

    public Task<MeetingDetailsAddResult> AddNoteAfterGateAsync(
        Guid actorEmployeeId,
        CalendarMeetingDetailsParentDto parent,
        MeetingDetailsAddNoteDocument document,
        CancellationToken cancellationToken = default) =>
        AppendAsync(
            actorEmployeeId,
            parent,
            MeetingDetailsItemKinds.Note,
            document.Content,
            MeetingDetailsFieldNormalization.NoteContentMaxScalars,
            "content",
            "notes",
            (detailsId, authorId, order, now, content, ct) =>
            {
                var itemId = Guid.NewGuid();
                database.MeetingNotes.Add(new MeetingNote(itemId, detailsId, content, authorId, order, now));
                return Task.FromResult<Guid?>(itemId);
            },
            cancellationToken);

    public Task<MeetingDetailsAddResult> AddDiscussionPointAfterGateAsync(
        Guid actorEmployeeId,
        CalendarMeetingDetailsParentDto parent,
        MeetingDetailsAddDiscussionPointDocument document,
        CancellationToken cancellationToken = default) =>
        AppendAsync(
            actorEmployeeId,
            parent,
            MeetingDetailsItemKinds.DiscussionPoint,
            document.Content,
            MeetingDetailsFieldNormalization.ChildContentMaxScalars,
            "discussionPoints.content",
            "discussionPoints",
            (detailsId, authorId, order, now, content, ct) =>
            {
                var itemId = Guid.NewGuid();
                database.MeetingDiscussionPoints.Add(
                    new MeetingDiscussionPoint(itemId, detailsId, content, authorId, order, now));
                return Task.FromResult<Guid?>(itemId);
            },
            cancellationToken);

    public Task<MeetingDetailsAddResult> AddDecisionAfterGateAsync(
        Guid actorEmployeeId,
        CalendarMeetingDetailsParentDto parent,
        MeetingDetailsAddDecisionDocument document,
        CancellationToken cancellationToken = default) =>
        AppendAsync(
            actorEmployeeId,
            parent,
            MeetingDetailsItemKinds.Decision,
            document.Content,
            MeetingDetailsFieldNormalization.ChildContentMaxScalars,
            "decisions.content",
            "decisions",
            (detailsId, authorId, order, now, content, ct) =>
            {
                var itemId = Guid.NewGuid();
                database.MeetingDecisions.Add(
                    new MeetingDecision(itemId, detailsId, content, authorId, order, now));
                return Task.FromResult<Guid?>(itemId);
            },
            cancellationToken);

    public async Task<MeetingDetailsAddResult> AddActionItemAfterGateAsync(
        Guid actorEmployeeId,
        CalendarMeetingDetailsParentDto parent,
        MeetingDetailsAddActionItemDocument document,
        CancellationToken cancellationToken = default)
    {
        if (document.OwnerEmployeeId is Guid ownerId)
        {
            var ownerIsActive = await database.Employees
                .AsNoTracking()
                .AnyAsync(
                    employee => employee.Id == ownerId && employee.EmploymentStatus == EmploymentStatus.Active,
                    cancellationToken);
            if (!ownerIsActive)
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsAddResult.ValidationFailed(MeetingDetailsAggregateValidation.OwnerMustBeActiveDetail);
            }
        }

        return await AppendAsync(
            actorEmployeeId,
            parent,
            MeetingDetailsItemKinds.ActionItem,
            document.Description,
            MeetingDetailsFieldNormalization.ChildContentMaxScalars,
            "actionItems.description",
            "actionItems",
            (detailsId, authorId, order, now, description, ct) =>
            {
                var itemId = Guid.NewGuid();
                database.MeetingActionItems.Add(
                    new MeetingActionItem(
                        itemId,
                        detailsId,
                        description,
                        document.OwnerEmployeeId,
                        document.DueDate,
                        authorId,
                        order,
                        now));
                return Task.FromResult<Guid?>(itemId);
            },
            cancellationToken);
    }

    public async Task RecordManageDeniedAsync(
        Guid actorEmployeeId,
        Guid calendarEntryId,
        CancellationToken cancellationToken = default)
    {
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actorEmployeeId,
                MeetingDetailsAuditCodes.ModuleCode,
                MeetingDetailsAuditCodes.MeetingDetailsManageDenied,
                MeetingDetailsAuditCodes.ResourceType,
                calendarEntryId,
                SharedAuditOutcomes.Denied,
                BeforeSnapshot: null,
                AfterSnapshot: null,
                SnapshotSchemaVersion: null,
                timeProvider.GetUtcNow()),
            cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Shared append flow for every child kind: normalize the one piece of free text, lazily create the meeting
    /// details header on the first-ever add, enforce the per-collection cap, insert the new row attributed to the
    /// caller, touch the header, write an audit event and commit.
    /// </summary>
    private async Task<MeetingDetailsAddResult> AppendAsync(
        Guid actorEmployeeId,
        CalendarMeetingDetailsParentDto parent,
        string itemKind,
        string rawContent,
        int maxScalars,
        string fieldLabel,
        string collectionLabel,
        Func<Guid, Guid, int, DateTimeOffset, string, CancellationToken, Task<Guid?>> insertChild,
        CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("AppendAsync requires an open mutation transaction.");
        }

        try
        {
            if (!MeetingDetailsFieldNormalization.TryNormalizeRequiredFreeText(
                    rawContent,
                    maxScalars,
                    fieldLabel,
                    out var content,
                    out var error))
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsAddResult.ValidationFailed(error!);
            }

            var details = await database.MeetingDetails
                .TagWith(MeetingDetailsForUpdateCommandInterceptor.DetailsForUpdateTag)
                .SingleOrDefaultAsync(row => row.CalendarEntryId == parent.CalendarEntryId, cancellationToken);

            var now = timeProvider.GetUtcNow();
            if (details is null)
            {
                details = new MeetingDetailsAggregate(Guid.NewGuid(), parent.CalendarEntryId, now, now, Guid.NewGuid());
                database.MeetingDetails.Add(details);
            }

            var activeCount = await CountActiveAsync(details.Id, itemKind, cancellationToken);
            if (!MeetingDetailsAggregateValidation.TryValidateCollectionCap(activeCount, collectionLabel, out var capError))
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsAddResult.ValidationFailed(capError!);
            }

            var itemId = await insertChild(details.Id, actorEmployeeId, activeCount, now, content, cancellationToken);

            details.UpdatedAt = now;
            details.RowVersion = Guid.NewGuid();

            using var snapshot = MeetingDetailsAuditSnapshots.BuildItemAddedMetadata(
                parent.CalendarEntryId,
                details.Id,
                itemId ?? Guid.Empty,
                parent.EntryType,
                itemKind,
                actorEmployeeId);

            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    actorEmployeeId,
                    MeetingDetailsAuditCodes.ModuleCode,
                    MeetingDetailsAuditCodes.MeetingDetailsItemAdded,
                    MeetingDetailsAuditCodes.ResourceType,
                    parent.CalendarEntryId,
                    SharedAuditOutcomes.Succeeded,
                    BeforeSnapshot: null,
                    snapshot,
                    MeetingDetailsAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);

            await database.SaveChangesAsync(cancellationToken);
            await database.Database.CurrentTransaction!.CommitAsync(cancellationToken);

            var response = await MeetingDetailsMapping.LoadActiveAggregateAsync(
                database,
                parent.CalendarEntryId,
                parent,
                cancellationToken);
            return response is null
                ? new MeetingDetailsAddResult.NotFound()
                : new MeetingDetailsAddResult.Success(response);
        }
        catch
        {
            await RollbackCurrentAsync(cancellationToken);
            throw;
        }
    }

    private Task<int> CountActiveAsync(Guid detailsId, string itemKind, CancellationToken cancellationToken) =>
        itemKind switch
        {
            MeetingDetailsItemKinds.Note => database.MeetingNotes.CountAsync(
                row => row.MeetingDetailsId == detailsId && row.RemovedAt == null, cancellationToken),
            MeetingDetailsItemKinds.DiscussionPoint => database.MeetingDiscussionPoints.CountAsync(
                row => row.MeetingDetailsId == detailsId && row.RemovedAt == null, cancellationToken),
            MeetingDetailsItemKinds.Decision => database.MeetingDecisions.CountAsync(
                row => row.MeetingDetailsId == detailsId && row.RemovedAt == null, cancellationToken),
            MeetingDetailsItemKinds.ActionItem => database.MeetingActionItems.CountAsync(
                row => row.MeetingDetailsId == detailsId && row.RemovedAt == null, cancellationToken),
            _ => throw new ArgumentOutOfRangeException(nameof(itemKind), itemKind, "Unknown meeting details item kind."),
        };

    private async Task<CurrentEmployeeAuthorizationContext?> ResolveActiveCallerAsync(
        Guid actorEmployeeId,
        CancellationToken cancellationToken)
    {
        var identity = await identityAccessor.ReadAsync(cancellationToken);
        if (!identity.IsAuthenticated)
        {
            return null;
        }

        var context = await employeeResolver.ResolveAsync(identity, cancellationToken);
        if (context is null ||
            context.EmployeeId != actorEmployeeId ||
            !string.Equals(context.EmploymentStatus, "Active", StringComparison.Ordinal))
        {
            return null;
        }

        return context;
    }

    private async Task RollbackCurrentAsync(CancellationToken cancellationToken)
    {
        var transaction = database.Database.CurrentTransaction;
        if (transaction is null)
        {
            return;
        }

        await transaction.RollbackAsync(cancellationToken);
        await transaction.DisposeAsync();
        database.ChangeTracker.Clear();
    }
}
