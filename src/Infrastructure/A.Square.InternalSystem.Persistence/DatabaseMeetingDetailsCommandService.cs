using System.Data;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.MeetingDetails.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.Persistence;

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

            if (!MeetingDetailsAuthorization.CanManage(
                    caller,
                    parent.EntryType,
                    parent.DepartmentId,
                    parent.CreatedByEmployeeId))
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

    public async Task<MeetingDetailsCreateResult> CreateAfterGateAsync(
        Guid actorEmployeeId,
        CalendarMeetingDetailsParentDto parent,
        MeetingDetailsCreateDocument document,
        CancellationToken cancellationToken = default)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("CreateAfterGateAsync requires an open mutation transaction.");
        }

        try
        {
            if (!TryNormalizeCreate(document, out var normalized, out var validationError))
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsCreateResult.ValidationFailed(validationError!);
            }

            var ownerError = await ValidateOwnersActiveAsync(normalized.ActionItems, cancellationToken);
            if (ownerError is not null)
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsCreateResult.ValidationFailed(ownerError);
            }

            var exists = await database.MeetingDetails
                .AnyAsync(row => row.CalendarEntryId == parent.CalendarEntryId, cancellationToken);
            if (exists)
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsCreateResult.Conflict("Meeting details already exist for this calendar entry.");
            }

            var now = timeProvider.GetUtcNow();
            var detailsId = Guid.NewGuid();
            var details = new MeetingDetailsAggregate(
                detailsId,
                parent.CalendarEntryId,
                normalized.Summary,
                normalized.AdditionalNotes,
                actorEmployeeId,
                now,
                now,
                Guid.NewGuid());

            database.MeetingDetails.Add(details);
            AddChildren(detailsId, normalized, now);

            using var afterSnapshot = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                parent.CalendarEntryId,
                detailsId,
                parent.EntryType,
                normalized.Summary is not null,
                normalized.AdditionalNotes is not null,
                normalized.DiscussionPoints.Count,
                normalized.Decisions.Count,
                normalized.ActionItems.Count,
                actorEmployeeId);

            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    actorEmployeeId,
                    MeetingDetailsAuditCodes.ModuleCode,
                    MeetingDetailsAuditCodes.MeetingDetailsCreated,
                    MeetingDetailsAuditCodes.ResourceType,
                    parent.CalendarEntryId,
                    SharedAuditOutcomes.Succeeded,
                    BeforeSnapshot: null,
                    afterSnapshot,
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
                ? new MeetingDetailsCreateResult.ValidationFailed("Created meeting details could not be loaded.")
                : new MeetingDetailsCreateResult.Success(response);
        }
        catch (DbUpdateException exception) when (IsMeetingDetailsCalendarEntryUniqueViolation(exception))
        {
            await RollbackCurrentAsync(cancellationToken);
            return new MeetingDetailsCreateResult.Conflict("Meeting details already exist for this calendar entry.");
        }
        catch
        {
            await RollbackCurrentAsync(cancellationToken);
            throw;
        }
    }

    public async Task<MeetingDetailsUpdateResult> UpdateAfterGateAsync(
        Guid actorEmployeeId,
        CalendarMeetingDetailsParentDto parent,
        MeetingDetailsPatchDocument document,
        CancellationToken cancellationToken = default)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("UpdateAfterGateAsync requires an open mutation transaction.");
        }

        try
        {
            var details = await database.MeetingDetails
                .Where(row => row.CalendarEntryId == parent.CalendarEntryId)
                .TagWith(MeetingDetailsForUpdateCommandInterceptor.DetailsForUpdateTag)
                .SingleOrDefaultAsync(cancellationToken);
            if (details is null)
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsUpdateResult.NotFound();
            }

            if (document.RowVersion != details.RowVersion)
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsUpdateResult.ConcurrencyConflict();
            }

            var currentDiscussion = await database.MeetingDiscussionPoints
                .Where(row => row.MeetingDetailsId == details.Id && row.RemovedAt == null)
                .OrderBy(row => row.DisplayOrder)
                .ToListAsync(cancellationToken);
            var currentDecisions = await database.MeetingDecisions
                .Where(row => row.MeetingDetailsId == details.Id && row.RemovedAt == null)
                .OrderBy(row => row.DisplayOrder)
                .ToListAsync(cancellationToken);
            var currentActionItems = await database.MeetingActionItems
                .Where(row => row.MeetingDetailsId == details.Id && row.RemovedAt == null)
                .OrderBy(row => row.DisplayOrder)
                .ToListAsync(cancellationToken);

            if (!TryNormalizePatch(
                    document,
                    details,
                    currentDiscussion,
                    currentDecisions,
                    currentActionItems,
                    out var proposed,
                    out var changedFields,
                    out var validationError))
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsUpdateResult.ValidationFailed(validationError!);
            }

            var ownerError = await ValidateOwnersActiveAsync(
                document.ActionItemsSpecified ? proposed.ActionItems : null,
                cancellationToken);
            if (ownerError is not null)
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsUpdateResult.ValidationFailed(ownerError);
            }

            if (changedFields.Count == 0)
            {
                await RollbackCurrentAsync(cancellationToken);
                var noOp = await MeetingDetailsMapping.LoadActiveAggregateAsync(
                    database,
                    parent.CalendarEntryId,
                    parent,
                    cancellationToken);
                return noOp is null
                    ? new MeetingDetailsUpdateResult.NotFound()
                    : new MeetingDetailsUpdateResult.NoOp(noOp);
            }

            var now = timeProvider.GetUtcNow();
            using var beforeSnapshot = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                parent.CalendarEntryId,
                details.Id,
                parent.EntryType,
                details.Summary is not null,
                details.AdditionalNotes is not null,
                currentDiscussion.Count,
                currentDecisions.Count,
                currentActionItems.Count,
                details.RecordedByEmployeeId);

            details.Summary = proposed.Summary;
            details.AdditionalNotes = proposed.AdditionalNotes;
            details.UpdatedAt = now;

            if (document.DiscussionPointsSpecified)
            {
                SoftReplaceDiscussion(currentDiscussion, proposed.DiscussionPoints, details.Id, now);
            }

            if (document.DecisionsSpecified)
            {
                SoftReplaceDecisions(currentDecisions, proposed.Decisions, details.Id, now);
            }

            if (document.ActionItemsSpecified)
            {
                SoftReplaceActionItems(currentActionItems, proposed.ActionItems, details.Id, now);
            }

            using var afterSnapshot = MeetingDetailsAuditSnapshots.BuildStateMetadata(
                parent.CalendarEntryId,
                details.Id,
                parent.EntryType,
                proposed.Summary is not null,
                proposed.AdditionalNotes is not null,
                proposed.DiscussionPoints.Count,
                proposed.Decisions.Count,
                proposed.ActionItems.Count,
                details.RecordedByEmployeeId,
                changedFields);

            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    actorEmployeeId,
                    MeetingDetailsAuditCodes.ModuleCode,
                    MeetingDetailsAuditCodes.MeetingDetailsUpdated,
                    MeetingDetailsAuditCodes.ResourceType,
                    parent.CalendarEntryId,
                    SharedAuditOutcomes.Succeeded,
                    beforeSnapshot,
                    afterSnapshot,
                    MeetingDetailsAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                await RollbackCurrentAsync(cancellationToken);
                return new MeetingDetailsUpdateResult.ConcurrencyConflict();
            }

            await database.Database.CurrentTransaction!.CommitAsync(cancellationToken);

            var response = await MeetingDetailsMapping.LoadActiveAggregateAsync(
                database,
                parent.CalendarEntryId,
                parent,
                cancellationToken);
            return response is null
                ? new MeetingDetailsUpdateResult.NotFound()
                : new MeetingDetailsUpdateResult.Success(response);
        }
        catch
        {
            await RollbackCurrentAsync(cancellationToken);
            throw;
        }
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

    private void SoftReplaceDiscussion(
        List<MeetingDiscussionPoint> current,
        IReadOnlyList<NormalizedChildText> proposed,
        Guid detailsId,
        DateTimeOffset now)
    {
        foreach (var row in current)
        {
            row.RemovedAt = now;
        }

        for (var index = 0; index < proposed.Count; index++)
        {
            database.MeetingDiscussionPoints.Add(new MeetingDiscussionPoint(
                Guid.NewGuid(),
                detailsId,
                proposed[index].Content,
                index,
                now));
        }
    }

    private void SoftReplaceDecisions(
        List<MeetingDecision> current,
        IReadOnlyList<NormalizedChildText> proposed,
        Guid detailsId,
        DateTimeOffset now)
    {
        foreach (var row in current)
        {
            row.RemovedAt = now;
        }

        for (var index = 0; index < proposed.Count; index++)
        {
            database.MeetingDecisions.Add(new MeetingDecision(
                Guid.NewGuid(),
                detailsId,
                proposed[index].Content,
                index,
                now));
        }
    }

    private void SoftReplaceActionItems(
        List<MeetingActionItem> current,
        IReadOnlyList<NormalizedActionItem> proposed,
        Guid detailsId,
        DateTimeOffset now)
    {
        foreach (var row in current)
        {
            row.RemovedAt = now;
        }

        for (var index = 0; index < proposed.Count; index++)
        {
            var item = proposed[index];
            database.MeetingActionItems.Add(new MeetingActionItem(
                Guid.NewGuid(),
                detailsId,
                item.Description,
                item.OwnerEmployeeId,
                item.DueDate,
                index,
                now));
        }
    }

    private void AddChildren(Guid detailsId, NormalizedAggregate normalized, DateTimeOffset now)
    {
        for (var index = 0; index < normalized.DiscussionPoints.Count; index++)
        {
            database.MeetingDiscussionPoints.Add(new MeetingDiscussionPoint(
                Guid.NewGuid(),
                detailsId,
                normalized.DiscussionPoints[index].Content,
                index,
                now));
        }

        for (var index = 0; index < normalized.Decisions.Count; index++)
        {
            database.MeetingDecisions.Add(new MeetingDecision(
                Guid.NewGuid(),
                detailsId,
                normalized.Decisions[index].Content,
                index,
                now));
        }

        for (var index = 0; index < normalized.ActionItems.Count; index++)
        {
            var item = normalized.ActionItems[index];
            database.MeetingActionItems.Add(new MeetingActionItem(
                Guid.NewGuid(),
                detailsId,
                item.Description,
                item.OwnerEmployeeId,
                item.DueDate,
                index,
                now));
        }
    }

    private async Task<string?> ValidateOwnersActiveAsync(
        IReadOnlyList<NormalizedActionItem>? actionItems,
        CancellationToken cancellationToken)
    {
        if (actionItems is null || actionItems.Count == 0)
        {
            return null;
        }

        var ownerIds = actionItems
            .Where(item => item.OwnerEmployeeId is not null)
            .Select(item => item.OwnerEmployeeId!.Value)
            .Distinct()
            .ToArray();
        if (ownerIds.Length == 0)
        {
            return null;
        }

        var activeCount = await database.Employees
            .AsNoTracking()
            .CountAsync(
                employee => ownerIds.Contains(employee.Id) &&
                            employee.EmploymentStatus == EmploymentStatus.Active,
                cancellationToken);

        return activeCount == ownerIds.Length
            ? null
            : MeetingDetailsAggregateValidation.OwnerMustBeActiveDetail;
    }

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

    private static bool IsMeetingDetailsCalendarEntryUniqueViolation(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres &&
                postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
                string.Equals(postgres.ConstraintName, "uq_meeting_details_calendar_entry_id", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryNormalizeCreate(
        MeetingDetailsCreateDocument document,
        out NormalizedAggregate normalized,
        out string? error)
    {
        normalized = default!;
        error = null;

        if (!MeetingDetailsFieldNormalization.TryNormalizeOptionalFreeText(
                document.Summary,
                MeetingDetailsFieldNormalization.SummaryMaxScalars,
                "summary",
                out var summary,
                out error) ||
            !MeetingDetailsFieldNormalization.TryNormalizeOptionalFreeText(
                document.AdditionalNotes,
                MeetingDetailsFieldNormalization.AdditionalNotesMaxScalars,
                "additionalNotes",
                out var notes,
                out error))
        {
            return false;
        }

        if (!TryNormalizeDiscussion(document.DiscussionPoints, out var discussion, out error) ||
            !TryNormalizeDecisions(document.Decisions, out var decisions, out error) ||
            !TryNormalizeActionItems(document.ActionItems, out var actionItems, out error))
        {
            return false;
        }

        if (!MeetingDetailsAggregateValidation.HasNonEmptyContent(
                summary,
                notes,
                discussion.Count,
                decisions.Count,
                actionItems.Count))
        {
            error = MeetingDetailsAggregateValidation.EmptyAggregateDetail;
            return false;
        }

        normalized = new NormalizedAggregate(summary, notes, discussion, decisions, actionItems);
        return true;
    }

    private static bool TryNormalizePatch(
        MeetingDetailsPatchDocument document,
        MeetingDetailsAggregate details,
        IReadOnlyList<MeetingDiscussionPoint> currentDiscussion,
        IReadOnlyList<MeetingDecision> currentDecisions,
        IReadOnlyList<MeetingActionItem> currentActionItems,
        out NormalizedAggregate proposed,
        out List<string> changedFields,
        out string? error)
    {
        proposed = default!;
        changedFields = [];
        error = null;

        string? summary = details.Summary;
        if (document.SummarySpecified)
        {
            if (!MeetingDetailsFieldNormalization.TryNormalizeOptionalFreeText(
                    document.Summary,
                    MeetingDetailsFieldNormalization.SummaryMaxScalars,
                    "summary",
                    out summary,
                    out error))
            {
                return false;
            }
        }

        string? notes = details.AdditionalNotes;
        if (document.AdditionalNotesSpecified)
        {
            if (!MeetingDetailsFieldNormalization.TryNormalizeOptionalFreeText(
                    document.AdditionalNotes,
                    MeetingDetailsFieldNormalization.AdditionalNotesMaxScalars,
                    "additionalNotes",
                    out notes,
                    out error))
            {
                return false;
            }
        }

        IReadOnlyList<NormalizedChildText> discussion;
        if (document.DiscussionPointsSpecified)
        {
            if (!TryNormalizeDiscussion(document.DiscussionPoints, out var normalizedDiscussion, out error))
            {
                return false;
            }

            discussion = normalizedDiscussion;
        }
        else
        {
            discussion = currentDiscussion
                .Select(row => new NormalizedChildText(row.Content))
                .ToArray();
        }

        IReadOnlyList<NormalizedChildText> decisions;
        if (document.DecisionsSpecified)
        {
            if (!TryNormalizeDecisions(document.Decisions, out var normalizedDecisions, out error))
            {
                return false;
            }

            decisions = normalizedDecisions;
        }
        else
        {
            decisions = currentDecisions
                .Select(row => new NormalizedChildText(row.Content))
                .ToArray();
        }

        IReadOnlyList<NormalizedActionItem> actionItems;
        if (document.ActionItemsSpecified)
        {
            if (!TryNormalizeActionItems(document.ActionItems, out var normalizedActionItems, out error))
            {
                return false;
            }

            actionItems = normalizedActionItems;
        }
        else
        {
            actionItems = currentActionItems
                .Select(row => new NormalizedActionItem(row.Description, row.OwnerEmployeeId, row.DueDate))
                .ToArray();
        }

        if (!MeetingDetailsAggregateValidation.HasNonEmptyContent(
                summary,
                notes,
                discussion.Count,
                decisions.Count,
                actionItems.Count))
        {
            error = MeetingDetailsAggregateValidation.EmptyAggregateDetail;
            return false;
        }

        if (!string.Equals(summary, details.Summary, StringComparison.Ordinal))
        {
            changedFields.Add(MeetingDetailsAuditChangedFields.Summary);
        }

        if (!string.Equals(notes, details.AdditionalNotes, StringComparison.Ordinal))
        {
            changedFields.Add(MeetingDetailsAuditChangedFields.AdditionalNotes);
        }

        if (document.DiscussionPointsSpecified &&
            !DiscussionEquivalent(currentDiscussion, discussion))
        {
            changedFields.Add(MeetingDetailsAuditChangedFields.DiscussionPoints);
        }

        if (document.DecisionsSpecified && !DecisionEquivalent(currentDecisions, decisions))
        {
            changedFields.Add(MeetingDetailsAuditChangedFields.Decisions);
        }

        if (document.ActionItemsSpecified && !ActionItemsEquivalent(currentActionItems, actionItems))
        {
            changedFields.Add(MeetingDetailsAuditChangedFields.ActionItems);
        }

        changedFields = MeetingDetailsAuditSnapshots.SortChangedFields(changedFields).ToList();
        proposed = new NormalizedAggregate(summary, notes, discussion, decisions, actionItems);
        return true;
    }

    private static bool DiscussionEquivalent(
        IReadOnlyList<MeetingDiscussionPoint> current,
        IReadOnlyList<NormalizedChildText> proposed)
    {
        if (current.Count != proposed.Count)
        {
            return false;
        }

        for (var index = 0; index < current.Count; index++)
        {
            if (!string.Equals(current[index].Content, proposed[index].Content, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static bool DecisionEquivalent(
        IReadOnlyList<MeetingDecision> current,
        IReadOnlyList<NormalizedChildText> proposed)
    {
        if (current.Count != proposed.Count)
        {
            return false;
        }

        for (var index = 0; index < current.Count; index++)
        {
            if (!string.Equals(current[index].Content, proposed[index].Content, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ActionItemsEquivalent(
        IReadOnlyList<MeetingActionItem> current,
        IReadOnlyList<NormalizedActionItem> proposed)
    {
        if (current.Count != proposed.Count)
        {
            return false;
        }

        for (var index = 0; index < current.Count; index++)
        {
            if (!string.Equals(current[index].Description, proposed[index].Description, StringComparison.Ordinal) ||
                current[index].OwnerEmployeeId != proposed[index].OwnerEmployeeId ||
                current[index].DueDate != proposed[index].DueDate)
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryNormalizeDiscussion(
        IReadOnlyList<MeetingDetailsDiscussionPointInput>? items,
        out IReadOnlyList<NormalizedChildText> normalized,
        out string? error)
    {
        normalized = Array.Empty<NormalizedChildText>();
        error = null;
        items ??= Array.Empty<MeetingDetailsDiscussionPointInput>();
        if (!MeetingDetailsAggregateValidation.TryValidateCollectionCap(items.Count, "discussionPoints", out error))
        {
            return false;
        }

        var list = new List<NormalizedChildText>(items.Count);
        foreach (var item in items)
        {
            if (!MeetingDetailsFieldNormalization.TryNormalizeRequiredFreeText(
                    item.Content,
                    MeetingDetailsFieldNormalization.ChildContentMaxScalars,
                    "discussionPoints.content",
                    out var content,
                    out error))
            {
                return false;
            }

            list.Add(new NormalizedChildText(content));
        }

        normalized = list;
        return true;
    }

    private static bool TryNormalizeDecisions(
        IReadOnlyList<MeetingDetailsDecisionInput>? items,
        out IReadOnlyList<NormalizedChildText> normalized,
        out string? error)
    {
        normalized = Array.Empty<NormalizedChildText>();
        error = null;
        items ??= Array.Empty<MeetingDetailsDecisionInput>();
        if (!MeetingDetailsAggregateValidation.TryValidateCollectionCap(items.Count, "decisions", out error))
        {
            return false;
        }

        var list = new List<NormalizedChildText>(items.Count);
        foreach (var item in items)
        {
            if (!MeetingDetailsFieldNormalization.TryNormalizeRequiredFreeText(
                    item.Content,
                    MeetingDetailsFieldNormalization.ChildContentMaxScalars,
                    "decisions.content",
                    out var content,
                    out error))
            {
                return false;
            }

            list.Add(new NormalizedChildText(content));
        }

        normalized = list;
        return true;
    }

    private static bool TryNormalizeActionItems(
        IReadOnlyList<MeetingDetailsActionItemInput>? items,
        out IReadOnlyList<NormalizedActionItem> normalized,
        out string? error)
    {
        normalized = Array.Empty<NormalizedActionItem>();
        error = null;
        items ??= Array.Empty<MeetingDetailsActionItemInput>();
        if (!MeetingDetailsAggregateValidation.TryValidateCollectionCap(items.Count, "actionItems", out error))
        {
            return false;
        }

        var list = new List<NormalizedActionItem>(items.Count);
        foreach (var item in items)
        {
            if (!MeetingDetailsFieldNormalization.TryNormalizeRequiredFreeText(
                    item.Description,
                    MeetingDetailsFieldNormalization.ChildContentMaxScalars,
                    "actionItems.description",
                    out var description,
                    out error))
            {
                return false;
            }

            list.Add(new NormalizedActionItem(description, item.OwnerEmployeeId, item.DueDate));
        }

        normalized = list;
        return true;
    }

    private sealed record NormalizedChildText(string Content);

    private sealed record NormalizedActionItem(string Description, Guid? OwnerEmployeeId, DateOnly? DueDate);

    private sealed record NormalizedAggregate(
        string? Summary,
        string? AdditionalNotes,
        IReadOnlyList<NormalizedChildText> DiscussionPoints,
        IReadOnlyList<NormalizedChildText> Decisions,
        IReadOnlyList<NormalizedActionItem> ActionItems);
}
