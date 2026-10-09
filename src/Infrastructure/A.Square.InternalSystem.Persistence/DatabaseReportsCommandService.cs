using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Reports.Application;
using A.Square.InternalSystem.Reports.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseReportsCommandService(
    InternalSystemDbContext database,
    ISharedAuditEventWriter auditWriter,
    IFileObjectStore objectStore,
    IFileScanner scanner,
    IStoredFileObjectService storedFileObjects,
    TimeProvider timeProvider) : IReportsCommandService
{
    public async Task<ReportMutationResult> CreateAsync(CurrentEmployeeAuthorizationContext caller, ReportCreateDocument document, CancellationToken cancellationToken = default)
    {
        if (!ReportsRules.TryNormalizeContent(document.Title, document.Body, out var title, out var body, out var error))
            return new ReportMutationResult.ValidationFailed(error);
        var now = timeProvider.GetUtcNow();
        var report = new Report(Guid.NewGuid(), caller.EmployeeId, title, body, now, Guid.NewGuid());
        database.Reports.Add(report);
        await AuditAsync(caller.EmployeeId, report.Id, "ReportCreated", now, cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
        return new ReportMutationResult.Success(await MapDetailAsync(report, caller.EmployeeId, cancellationToken));
    }

    public async Task<ReportMutationResult> UpdateAsync(CurrentEmployeeAuthorizationContext caller, Guid reportId, ReportUpdateDocument document, CancellationToken cancellationToken = default)
    {
        var report = await database.Reports.SingleOrDefaultAsync(item => item.Id == reportId && item.AuthorEmployeeId == caller.EmployeeId, cancellationToken);
        if (report is null) return new ReportMutationResult.NotFound();
        if (report.RowVersion != document.RowVersion) return new ReportMutationResult.Conflict();
        if (report.Status is not (ReportStatuses.Draft or ReportStatuses.Returned)) return new ReportMutationResult.InvalidLifecycle("Only draft or returned reports can be edited.");
        if (!ReportsRules.TryNormalizeContent(document.Title, document.Body, out var title, out var body, out var error)) return new ReportMutationResult.ValidationFailed(error);
        if (report.Title == title && report.Body == body) return new ReportMutationResult.Success(await MapDetailAsync(report, caller.EmployeeId, cancellationToken));
        var now = timeProvider.GetUtcNow();
        report.Edit(title, body, now);
        await AuditAsync(caller.EmployeeId, report.Id, "ReportUpdated", now, cancellationToken);
        return await SaveAndMapAsync(report, caller.EmployeeId, cancellationToken);
    }

    public async Task<ReportMutationResult> SubmitAsync(CurrentEmployeeAuthorizationContext caller, Guid reportId, Guid rowVersion, CancellationToken cancellationToken = default)
    {
        var report = await database.Reports.SingleOrDefaultAsync(item => item.Id == reportId && item.AuthorEmployeeId == caller.EmployeeId, cancellationToken);
        if (report is null) return new ReportMutationResult.NotFound();
        if (report.RowVersion != rowVersion) return new ReportMutationResult.Conflict();
        if (!ReportsRules.CanSubmit(caller)) return new ReportMutationResult.InvalidLifecycle("Only active employees can submit reports.");
        if (report.Status is not (ReportStatuses.Draft or ReportStatuses.Returned)) return new ReportMutationResult.InvalidLifecycle("Only draft or returned reports can be submitted.");

        var recipients = await ResolveRecipientsAsync(caller, cancellationToken);
        if (recipients.Count == 0) return new ReportMutationResult.InvalidLifecycle("The required active report recipient is not configured.");
        var now = timeProvider.GetUtcNow();
        var submission = report.Submit(now);
        foreach (var recipient in recipients.DistinctBy(item => item.EmployeeId))
            database.ReportRecipients.Add(new ReportRecipient(Guid.NewGuid(), report.Id, submission, recipient.EmployeeId, recipient.Kind, now));
        await AuditAsync(caller.EmployeeId, report.Id, "ReportSubmitted", now, cancellationToken);
        return await SaveAndMapAsync(report, caller.EmployeeId, cancellationToken);
    }

    public async Task<ReportMutationResult> ReviewAsync(CurrentEmployeeAuthorizationContext caller, Guid reportId, ReportReviewDocument document, CancellationToken cancellationToken = default)
    {
        var report = await database.Reports.SingleOrDefaultAsync(item => item.Id == reportId, cancellationToken);
        if (report is null) return new ReportMutationResult.NotFound();
        var recipient = await database.ReportRecipients.SingleOrDefaultAsync(item => item.ReportId == reportId && item.SubmissionNumber == report.SubmissionNumber && item.ReviewerEmployeeId == caller.EmployeeId, cancellationToken);
        if (recipient is null) return new ReportMutationResult.NotFound();
        if (report.RowVersion != document.RowVersion) return new ReportMutationResult.Conflict();
        if (report.Status != ReportStatuses.Submitted || recipient.Decision != ReportDecisions.Pending) return new ReportMutationResult.InvalidLifecycle("This report is no longer awaiting this review.");
        if (document.Decision is not (ReportDecisions.Approved or ReportDecisions.Returned)) return new ReportMutationResult.ValidationFailed("Decision must be Approved or Returned.");
        var comment = ReportsRules.CanonicalTrimToNull(document.Comment);
        if (comment is not null && ReportsRules.ScalarCount(comment) > ReportsRules.CommentMax) return new ReportMutationResult.ValidationFailed("Comment must not exceed 4000 Unicode characters.");
        if (document.Decision == ReportDecisions.Returned && comment is null) return new ReportMutationResult.ValidationFailed("A return comment is required.");
        var now = timeProvider.GetUtcNow();
        recipient.Review(document.Decision, comment, now);
        string action;
        if (document.Decision == ReportDecisions.Returned)
        {
            report.MarkReturned(now);
            action = "ReportReturned";
        }
        else
        {
            var anyPendingOther = await database.ReportRecipients.AsNoTracking().AnyAsync(item => item.ReportId == report.Id && item.SubmissionNumber == report.SubmissionNumber && item.Id != recipient.Id && item.Decision == ReportDecisions.Pending, cancellationToken);
            if (anyPendingOther)
            {
                report.Touch(now);
                action = "ReportReviewApproved";
            }
            else if (await IsDownwardCascadeAsync(report.Id, cancellationToken))
            {
                var nextRecipients = await ResolveNextDownwardRecipientsAsync(recipient.RecipientKind, cancellationToken);
                if (nextRecipients.Count == 0)
                {
                    report.MarkApproved(now);
                    action = "ReportApproved";
                }
                else
                {
                    var nextSubmission = report.AdvanceCascade(now);
                    foreach (var nextRecipient in nextRecipients.DistinctBy(item => item.EmployeeId))
                        database.ReportRecipients.Add(new ReportRecipient(Guid.NewGuid(), report.Id, nextSubmission, nextRecipient.EmployeeId, nextRecipient.Kind, now));
                    action = "ReportCascadeAdvanced";
                }
            }
            else if (recipient.RecipientKind == ReportRecipientKinds.DepartmentHead)
            {
                // A plain employee's report: the HOD just approved it, so it escalates up to the CEO
                // for final approval rather than being considered done.
                var ceos = await ActiveEmployeesWithRoleAsync([RoleCodes.CEO], cancellationToken);
                if (ceos.Count == 0)
                {
                    report.MarkApproved(now);
                    action = "ReportApproved";
                }
                else
                {
                    var nextSubmission = report.AdvanceCascade(now);
                    foreach (var ceo in ceos.DistinctBy(item => item.EmployeeId))
                        database.ReportRecipients.Add(new ReportRecipient(Guid.NewGuid(), report.Id, nextSubmission, ceo.EmployeeId, ReportRecipientKinds.Ceo, now));
                    action = "ReportCascadeAdvanced";
                }
            }
            else
            {
                report.MarkApproved(now);
                action = "ReportApproved";
            }
        }
        await AuditAsync(caller.EmployeeId, report.Id, action, now, cancellationToken);
        return await SaveAndMapAsync(report, caller.EmployeeId, cancellationToken);
    }

    public async Task<ReportMutationResult> AddAttachmentAsync(CurrentEmployeeAuthorizationContext caller, Guid reportId, ReportAttachmentUploadDocument document, CancellationToken cancellationToken = default)
    {
        var report = await database.Reports.SingleOrDefaultAsync(item => item.Id == reportId && item.AuthorEmployeeId == caller.EmployeeId, cancellationToken);
        if (report is null) return new ReportMutationResult.NotFound();
        if (report.RowVersion != document.RowVersion) return new ReportMutationResult.Conflict();
        if (report.Status is not (ReportStatuses.Draft or ReportStatuses.Returned)) return new ReportMutationResult.InvalidLifecycle("Attachments can be added only to draft or returned reports.");
        var (validated, error, tooLarge) = await FilesRepositoryContentValidator.ValidateUploadAsync(document.OriginalFileName, document.ContentType, document.DeclaredSizeBytes, document.Content, displayName: null, description: null, cancellationToken);
        if (tooLarge) return new ReportMutationResult.TooLarge();
        if (validated is null) return new ReportMutationResult.ValidationFailed(error ?? "Upload validation failed.");
        try
        {
            var verdict = await scanner.ScanAsync(new FileScanRequest(validated.OriginalFileName, validated.ContentType, validated.SizeBytes, validated.Sha256Hash, validated.TemporaryFilePath), cancellationToken);
            if (verdict == FileScanVerdict.Failed) return new ReportMutationResult.Unavailable();
            if (verdict != FileScanVerdict.Clean) return new ReportMutationResult.NotClean();
            var now = timeProvider.GetUtcNow();
            var attachmentId = Guid.NewGuid();
            var storedId = Guid.NewGuid();
            var blobKey = $"reports/{report.Id:D}/{attachmentId:D}";
            await using (var content = File.OpenRead(validated.TemporaryFilePath))
                await objectStore.UploadAsync(objectStore.ContainerName, blobKey, content, validated.ContentType, validated.SizeBytes, validated.Sha256Hash, cancellationToken);
            try
            {
                await storedFileObjects.RegisterAsync(new RegisterStoredFileObjectRequest(storedId, objectStore.ContainerName, blobKey, validated.ContentType, validated.SizeBytes, validated.Sha256Hash, FileScanStatuses.Clean, now, now), cancellationToken);
                database.ReportAttachments.Add(new ReportAttachment(attachmentId, report.Id, storedId, validated.OriginalFileName, caller.EmployeeId, now));
                report.Touch(now);
                await AuditAsync(caller.EmployeeId, report.Id, "ReportAttachmentAdded", now, cancellationToken);
                var result = await SaveAndMapAsync(report, caller.EmployeeId, cancellationToken);
                if (result is ReportMutationResult.Conflict)
                    await objectStore.DeleteIfExistsAsync(objectStore.ContainerName, blobKey, cancellationToken);
                return result;
            }
            catch (Exception operationFailure)
            {
                try { await objectStore.DeleteIfExistsAsync(objectStore.ContainerName, blobKey, cancellationToken); }
                catch (Exception compensationFailure) { throw new FileStorageConsistencyException(operationFailure, compensationFailure); }
                throw;
            }
        }
        catch (FileStorageUnavailableException) { return new ReportMutationResult.Unavailable(); }
        catch (FileStorageConsistencyException) { return new ReportMutationResult.Unavailable(); }
        finally { FilesRepositoryContentValidator.TryDeleteTemporaryUpload(validated.TemporaryFilePath); }
    }

    private async Task<List<(Guid EmployeeId, string Kind)>> ResolveRecipientsAsync(CurrentEmployeeAuthorizationContext caller, CancellationToken cancellationToken)
    {
        if (ReportsRules.IsCeo(caller))
        {
            var administrators = await ActiveEmployeesWithRoleAsync([RoleCodes.Administration], cancellationToken);
            return administrators.Select(item => (item.EmployeeId, ReportRecipientKinds.Administration)).ToList();
        }
        if (ReportsRules.IsHead(caller) || ReportsRules.IsAdministration(caller) || ReportsRules.IsCommitteeMember(caller))
        {
            var ceos = await ActiveEmployeesWithRoleAsync([RoleCodes.CEO], cancellationToken);
            return ceos.Select(item => (item.EmployeeId, ReportRecipientKinds.Ceo)).ToList();
        }
        if (caller.ActiveDepartmentId is null) return [];
        return await database.EmployeeRoleAssignments.AsNoTracking()
            .Where(assignment => assignment.EndedAt == null && assignment.ScopeDepartmentId == caller.ActiveDepartmentId)
            .Join(database.Roles.AsNoTracking().Where(role => role.Code == RoleCodes.HeadOfDepartment), assignment => assignment.RoleId, role => role.Id, (assignment, role) => assignment.EmployeeId)
            .Join(database.Employees.AsNoTracking().Where(employee => employee.EmploymentStatus == EmploymentStatus.Active), employeeId => employeeId, employee => employee.Id, (employeeId, employee) => new ValueTuple<Guid, string>(employeeId, ReportRecipientKinds.DepartmentHead))
            .ToListAsync(cancellationToken);
    }

    private async Task<bool> IsDownwardCascadeAsync(Guid reportId, CancellationToken cancellationToken)
    {
        var firstSubmissionKinds = await database.ReportRecipients.AsNoTracking()
            .Where(item => item.ReportId == reportId && item.SubmissionNumber == 1)
            .Select(item => item.RecipientKind)
            .Distinct()
            .ToListAsync(cancellationToken);
        return firstSubmissionKinds.Count == 1 && firstSubmissionKinds[0] == ReportRecipientKinds.Administration;
    }

    private async Task<List<(Guid EmployeeId, string Kind)>> ResolveNextDownwardRecipientsAsync(string currentKind, CancellationToken cancellationToken)
    {
        var nextKind = currentKind switch
        {
            ReportRecipientKinds.Administration => ReportRecipientKinds.DepartmentHead,
            ReportRecipientKinds.DepartmentHead => ReportRecipientKinds.Employee,
            _ => null,
        };

        while (nextKind is not null)
        {
            var recipients = await ActiveEmployeesAtDownwardLevelAsync(nextKind, cancellationToken);
            if (recipients.Count > 0) return recipients;
            nextKind = nextKind == ReportRecipientKinds.DepartmentHead ? ReportRecipientKinds.Employee : null;
        }

        return [];
    }

    private async Task<List<(Guid EmployeeId, string Kind)>> ActiveEmployeesAtDownwardLevelAsync(string recipientKind, CancellationToken cancellationToken)
    {
        var roleRows = await database.EmployeeRoleAssignments.AsNoTracking()
            .Where(assignment => assignment.EndedAt == null)
            .Join(database.Roles.AsNoTracking(), assignment => assignment.RoleId, role => role.Id, (assignment, role) => new { assignment.EmployeeId, role.Code })
            .Join(database.Employees.AsNoTracking().Where(employee => employee.EmploymentStatus == EmploymentStatus.Active), item => item.EmployeeId, employee => employee.Id, (item, employee) => item)
            .ToListAsync(cancellationToken);

        if (recipientKind == ReportRecipientKinds.DepartmentHead)
            return roleRows.Where(item => item.Code == RoleCodes.HeadOfDepartment)
                .Select(item => (item.EmployeeId, ReportRecipientKinds.DepartmentHead)).Distinct().ToList();

        var elevatedRoles = new[] { RoleCodes.CEO, RoleCodes.Administration, RoleCodes.HeadOfDepartment };
        return roleRows.GroupBy(item => item.EmployeeId)
            .Where(group => group.Any(item => item.Code == RoleCodes.Employee) && group.All(item => !elevatedRoles.Contains(item.Code)))
            .Select(group => (group.Key, ReportRecipientKinds.Employee))
            .ToList();
    }

    private async Task<List<(Guid EmployeeId, string RoleCode)>> ActiveEmployeesWithRoleAsync(string[] codes, CancellationToken cancellationToken) =>
        await database.EmployeeRoleAssignments.AsNoTracking().Where(assignment => assignment.EndedAt == null && assignment.ScopeDepartmentId == null)
            .Join(database.Roles.AsNoTracking().Where(role => codes.Contains(role.Code)), assignment => assignment.RoleId, role => role.Id, (assignment, role) => new { assignment.EmployeeId, role.Code })
            .Join(database.Employees.AsNoTracking().Where(employee => employee.EmploymentStatus == EmploymentStatus.Active), item => item.EmployeeId, employee => employee.Id, (item, employee) => new ValueTuple<Guid, string>(item.EmployeeId, item.Code))
            .ToListAsync(cancellationToken);

    private async Task<ReportMutationResult> SaveAndMapAsync(Report report, Guid viewerEmployeeId, CancellationToken cancellationToken)
    {
        try { await database.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { database.ChangeTracker.Clear(); return new ReportMutationResult.Conflict(); }
        return new ReportMutationResult.Success(await MapDetailAsync(report, viewerEmployeeId, cancellationToken));
    }

    private async Task<ReportDetailDto> MapDetailAsync(Report report, Guid viewerEmployeeId, CancellationToken cancellationToken) =>
        await new DatabaseReportsQueryService(database, objectStore).MapDetailAsync(report, viewerEmployeeId, cancellationToken);

    private Task AuditAsync(Guid actorId, Guid reportId, string action, DateTimeOffset now, CancellationToken cancellationToken) =>
        auditWriter.AppendAsync(new SharedAuditEventAppendRequest(Guid.NewGuid(), actorId, ReportsAuditCodes.ModuleCode, action, ReportsAuditCodes.ResourceType, reportId, SharedAuditOutcomes.Succeeded, null, null, null, now), cancellationToken);
}
