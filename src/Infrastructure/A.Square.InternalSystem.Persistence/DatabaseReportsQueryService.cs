using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Domain;
using A.Square.InternalSystem.Reports.Application;
using A.Square.InternalSystem.Reports.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseReportsQueryService(
    InternalSystemDbContext database,
    IFileObjectStore objectStore) : IReportsQueryService
{
    public Task<ReportCapabilitiesDto> GetCapabilitiesAsync(CurrentEmployeeAuthorizationContext caller, CancellationToken cancellationToken = default)
    {
        _ = cancellationToken;
        return Task.FromResult(new ReportCapabilitiesDto(true, ReportsRules.CanSubmit(caller), ReportsRules.CanReview(caller)));
    }

    public async Task<ReportListResult> ListAsync(CurrentEmployeeAuthorizationContext caller, ReportListQuery query, CancellationToken cancellationToken = default)
    {
        var reports = database.Reports.AsNoTracking();
        if (string.Equals(query.View, "inbox", StringComparison.Ordinal))
        {
            reports = reports.Where(report => database.ReportRecipients.Any(recipient =>
                recipient.ReportId == report.Id &&
                recipient.SubmissionNumber == report.SubmissionNumber &&
                recipient.ReviewerEmployeeId == caller.EmployeeId));
        }
        else
        {
            reports = reports.Where(report => report.AuthorEmployeeId == caller.EmployeeId);
        }

        if (query.Status is not null) reports = reports.Where(report => report.Status == query.Status);
        var count = await reports.CountAsync(cancellationToken);
        var rows = await reports.OrderByDescending(report => report.UpdatedAt).ThenBy(report => report.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(report => new ReportSummaryDto(
                report.Id,
                report.AuthorEmployeeId,
                report.Title,
                report.Status,
                report.SubmissionNumber,
                report.CreatedAt,
                report.UpdatedAt,
                report.SubmittedAt,
                report.CompletedAt,
                report.RowVersion,
                database.ReportAttachments.Count(attachment => attachment.ReportId == report.Id),
                database.ReportRecipients.Count(recipient => recipient.ReportId == report.Id && recipient.SubmissionNumber == report.SubmissionNumber && recipient.Decision == ReportDecisions.Pending),
                database.ReportRecipients
                    .Where(recipient => recipient.ReportId == report.Id && recipient.Decision == ReportDecisions.Returned)
                    .OrderByDescending(recipient => recipient.ReviewedAt)
                    .Select(recipient => recipient.Comment)
                    .FirstOrDefault(),
                database.ReportRecipients
                    .Where(recipient => recipient.ReportId == report.Id && recipient.SubmissionNumber == report.SubmissionNumber && recipient.ReviewerEmployeeId == caller.EmployeeId)
                    .Select(recipient => recipient.Decision)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken);
        return new ReportListResult(rows, query.Page, query.PageSize, count);
    }

    public async Task<ReportGetResult> GetAsync(CurrentEmployeeAuthorizationContext caller, Guid reportId, CancellationToken cancellationToken = default)
    {
        var report = await LoadVisibleReportAsync(caller, reportId, cancellationToken);
        if (report is null) return new ReportGetResult.NotFound();
        return new ReportGetResult.Success(await MapDetailAsync(report, caller.EmployeeId, cancellationToken));
    }

    public async Task<ReportDownloadResult> DownloadAttachmentAsync(CurrentEmployeeAuthorizationContext caller, Guid reportId, Guid attachmentId, CancellationToken cancellationToken = default)
    {
        if (await LoadVisibleReportAsync(caller, reportId, cancellationToken) is null) return new ReportDownloadResult.NotFound();
        var item = await database.ReportAttachments.AsNoTracking()
            .Where(attachment => attachment.Id == attachmentId && attachment.ReportId == reportId)
            .Join(database.StoredFileObjects.AsNoTracking(), attachment => attachment.StoredFileObjectId, stored => stored.Id, (attachment, stored) => new { attachment, stored })
            .SingleOrDefaultAsync(cancellationToken);
        if (item is null) return new ReportDownloadResult.NotFound();
        if (item.stored.ScanStatus != FileScanStatuses.Clean) return new ReportDownloadResult.NotClean();
        try
        {
            var stream = await objectStore.OpenReadAsync(item.stored.BlobContainer, item.stored.BlobKey, cancellationToken);
            return new ReportDownloadResult.Success(new ReportAttachmentDownload(stream, item.stored.ContentType, item.stored.SizeBytes, item.attachment.OriginalFileName));
        }
        catch (FileStorageNotFoundException) { return new ReportDownloadResult.Unavailable(); }
        catch (FileStorageUnavailableException) { return new ReportDownloadResult.Unavailable(); }
    }

    internal async Task<Report?> LoadVisibleReportAsync(CurrentEmployeeAuthorizationContext caller, Guid reportId, CancellationToken cancellationToken)
    {
        var ceo = caller.Roles.Any(role => role.RoleCode == RoleCodes.CEO && role.ScopeDepartmentId is null);
        return await database.Reports.AsNoTracking().SingleOrDefaultAsync(report =>
            report.Id == reportId &&
            (ceo || report.AuthorEmployeeId == caller.EmployeeId || database.ReportRecipients.Any(recipient => recipient.ReportId == report.Id && recipient.SubmissionNumber == report.SubmissionNumber && recipient.ReviewerEmployeeId == caller.EmployeeId)), cancellationToken);
    }

    internal async Task<ReportDetailDto> MapDetailAsync(Report report, Guid viewerEmployeeId, CancellationToken cancellationToken)
    {
        var recipientRows = await database.ReportRecipients.AsNoTracking()
            .Where(recipient => recipient.ReportId == report.Id)
            .OrderBy(recipient => recipient.SubmissionNumber).ThenBy(recipient => recipient.RecipientKind).ThenBy(recipient => recipient.ReviewerEmployeeId)
            .ToListAsync(cancellationToken);
        var viewerDecision = recipientRows.FirstOrDefault(recipient => recipient.SubmissionNumber == report.SubmissionNumber && recipient.ReviewerEmployeeId == viewerEmployeeId)?.Decision;
        var names = await LoadNamesAsync(recipientRows.Select(recipient => recipient.ReviewerEmployeeId), cancellationToken);
        var recipients = recipientRows
            .Select(recipient => new ReportRecipientDto(
                recipient.Id,
                recipient.SubmissionNumber,
                recipient.ReviewerEmployeeId,
                names.GetValueOrDefault(recipient.ReviewerEmployeeId, "Unknown"),
                ComputeInitials(names.GetValueOrDefault(recipient.ReviewerEmployeeId, "Unknown")),
                recipient.RecipientKind,
                recipient.Decision,
                recipient.Comment,
                recipient.AssignedAt,
                recipient.ReviewedAt))
            .ToList();
        var attachments = await database.ReportAttachments.AsNoTracking()
            .Where(attachment => attachment.ReportId == report.Id)
            .Join(database.StoredFileObjects.AsNoTracking(), attachment => attachment.StoredFileObjectId, stored => stored.Id,
                (attachment, stored) => new { attachment, stored })
            .OrderBy(item => item.attachment.UploadedAt).ThenBy(item => item.attachment.Id)
            .Select(item => new ReportAttachmentDto(item.attachment.Id, item.attachment.OriginalFileName, item.stored.ContentType, item.stored.SizeBytes, item.attachment.UploadedAt, item.attachment.UploadedByEmployeeId))
            .ToListAsync(cancellationToken);
        return new ReportDetailDto(report.Id, report.AuthorEmployeeId, report.Title, report.Body, report.Status, report.SubmissionNumber, report.CreatedAt, report.UpdatedAt, report.SubmittedAt, report.CompletedAt, report.RowVersion, recipients, attachments, viewerDecision);
    }

    private async Task<Dictionary<Guid, string>> LoadNamesAsync(IEnumerable<Guid> employeeIds, CancellationToken cancellationToken)
    {
        var ids = employeeIds.Distinct().ToArray();
        if (ids.Length == 0) return [];
        return await database.Employees.AsNoTracking()
            .Where(employee => ids.Contains(employee.Id))
            .ToDictionaryAsync(employee => employee.Id, employee => employee.DisplayName, cancellationToken);
    }

    private static string? ComputeInitials(string name)
    {
        var initials = name
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2)
            .Select(word => char.ToUpperInvariant(word[0]))
            .ToArray();
        return initials.Length == 0 ? null : new string(initials);
    }
}
