using A.Square.InternalSystem.Careers.Domain;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Services.Domain;
using A.Square.InternalSystem.Website.Submissions.Application.Review;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceManagement;
using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.Review;

/// <summary>
/// Reviewer reads. Only submissions that finished the security scan (<c>SecurityStatus = Clean</c>, which the
/// schema couples to a non-null business status) are visible; pending, rejected and failed intake stays hidden.
/// </summary>
internal sealed class SubmissionReviewQueryHandler(
    IInternalSystemDbSession dbContext,
    IFileObjectStore objectStore) : ISubmissionReviewQueries
{
    public async Task<SubmissionPage<CareerApplicationListItemDto>> ListCareerApplicationsAsync(
        SubmissionListQuery query,
        Guid? departmentScopeId,
        CancellationToken cancellationToken)
    {
        var source = VisibleCareerApplications(departmentScopeId);
        if (query.DepartmentId is { } filterDepartmentId)
        {
            var filteredOpportunityIds = dbContext.Set<CareerOpportunity>().AsNoTracking()
                .Where(opportunity => opportunity.DepartmentId == filterDepartmentId)
                .Select(opportunity => opportunity.Id);
            source = source.Where(row => filteredOpportunityIds.Contains(row.OpportunityId));
        }

        if (query.Status is not null)
        {
            source = source.Where(row => row.BusinessStatus == query.Status);
        }

        if (query.From is { } from)
        {
            source = source.Where(row => row.CreatedAt >= from);
        }

        if (query.To is { } to)
        {
            source = source.Where(row => row.CreatedAt < to);
        }

        var total = await source.CountAsync(cancellationToken);
        var items = await (
                from row in source.OrderByDescending(row => row.CreatedAt).ThenBy(row => row.Id)
                    .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
                join opportunity in dbContext.Set<CareerOpportunity>().AsNoTracking()
                    on row.OpportunityId equals opportunity.Id into opportunities
                from opportunity in opportunities.DefaultIfEmpty()
                orderby row.CreatedAt descending, row.Id
                select new CareerApplicationListItemDto(
                    row.Id,
                    row.ReferenceCode,
                    row.ApplicantName,
                    row.Email,
                    row.OpportunityId,
                    opportunity == null ? null : opportunity.Title,
                    row.BusinessStatus!,
                    row.CreatedAt))
            .ToListAsync(cancellationToken);
        return new SubmissionPage<CareerApplicationListItemDto>(query.Page, query.PageSize, total, items);
    }

    public async Task<CareerApplicationDetailDto?> GetCareerApplicationAsync(
        Guid id,
        Guid? departmentScopeId,
        CancellationToken cancellationToken)
    {
        var row = await VisibleCareerApplications(departmentScopeId)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (row is null)
        {
            return null;
        }

        var opportunity = await dbContext.Set<CareerOpportunity>().AsNoTracking()
            .Where(item => item.Id == row.OpportunityId)
            .Select(item => new { item.Title, item.Slug })
            .SingleOrDefaultAsync(cancellationToken);
        var cv = await dbContext.Set<CvFile>().AsNoTracking()
            .Where(item => item.ApplicationId == id)
            .OrderBy(item => item.UploadedAt)
            .Select(item => new SubmissionFileDto(
                item.Id, item.OriginalFilename, item.ContentType, item.SizeBytes, item.ScanStatus, item.UploadedAt))
            .FirstOrDefaultAsync(cancellationToken);
        var history = await dbContext.Set<CareerApplicationStatusHistory>().AsNoTracking()
            .Where(item => item.CareerApplicationId == id)
            .OrderBy(item => item.ChangedAt).ThenBy(item => item.Id)
            .Select(item => new SubmissionStatusHistoryDto(
                item.Id,
                item.PreviousBusinessStatus,
                item.NewBusinessStatus,
                item.ChangedAt,
                item.ReviewerSubject,
                item.ReviewerDisplaySnapshot,
                item.Reason))
            .ToListAsync(cancellationToken);

        return new CareerApplicationDetailDto(
            row.Id,
            row.ReferenceCode,
            row.OpportunityId,
            opportunity?.Title,
            opportunity?.Slug,
            row.ApplicantName,
            row.Email,
            row.Phone,
            row.CoverNote,
            row.BusinessStatus!,
            row.WorkflowVersion,
            row.PrivacyConsentAt,
            row.PrivacyPolicyVersion,
            row.CreatedAt,
            cv,
            history);
    }

    public async Task<ServiceOperationResult<SubmissionFileDownload>> OpenCareerApplicationCvAsync(
        Guid id,
        Guid? departmentScopeId,
        CancellationToken cancellationToken)
    {
        var visible = await VisibleCareerApplications(departmentScopeId).AnyAsync(item => item.Id == id, cancellationToken);
        var cv = visible
            ? await dbContext.Set<CvFile>().AsNoTracking()
                .Where(item => item.ApplicationId == id && item.ScanStatus == FileScanStatuses.Clean)
                .OrderBy(item => item.UploadedAt)
                .FirstOrDefaultAsync(cancellationToken)
            : null;
        if (cv is null)
        {
            return NotFound();
        }

        return await OpenAsync(cv.StorageKey, cv.ContentType, cv.OriginalFilename, cv.SizeBytes, cancellationToken);
    }

    public async Task<SubmissionPage<ServiceRequestListItemDto>> ListServiceRequestsAsync(
        SubmissionListQuery query,
        Guid? departmentScopeId,
        CancellationToken cancellationToken)
    {
        var source = VisibleServiceRequests(departmentScopeId);
        if (query.DepartmentId is { } filterDepartmentId)
        {
            source = source.Where(row => row.DepartmentId == filterDepartmentId);
        }

        if (query.Status is not null)
        {
            source = source.Where(row => row.BusinessStatus == query.Status);
        }

        if (query.From is { } from)
        {
            source = source.Where(row => row.CreatedAt >= from);
        }

        if (query.To is { } to)
        {
            source = source.Where(row => row.CreatedAt < to);
        }

        var total = await source.CountAsync(cancellationToken);
        var items = await source
            .OrderByDescending(row => row.CreatedAt).ThenBy(row => row.Id)
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(row => new ServiceRequestListItemDto(
                row.Id,
                row.ReferenceCode,
                row.RequesterName,
                row.Email,
                row.Organization,
                row.RequestTitle,
                row.DepartmentId,
                row.ServiceId,
                row.BusinessStatus!,
                row.CreatedAt))
            .ToListAsync(cancellationToken);
        return new SubmissionPage<ServiceRequestListItemDto>(query.Page, query.PageSize, total, items);
    }

    public async Task<ServiceRequestDetailDto?> GetServiceRequestAsync(
        Guid id,
        Guid? departmentScopeId,
        CancellationToken cancellationToken)
    {
        var row = await VisibleServiceRequests(departmentScopeId)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (row is null)
        {
            return null;
        }

        var serviceTitle = row.ServiceId is { } serviceId
            ? await dbContext.Set<Service>().AsNoTracking()
                .Where(item => item.Id == serviceId)
                .Select(item => item.Title)
                .SingleOrDefaultAsync(cancellationToken)
            : null;
        var attachments = await dbContext.Set<ServiceRequestAttachment>().AsNoTracking()
            .Where(item => item.ServiceRequestId == id)
            .OrderBy(item => item.UploadedAt).ThenBy(item => item.Id)
            .Select(item => new SubmissionFileDto(
                item.Id, item.OriginalFilename, item.ContentType, item.SizeBytes, item.ScanStatus, item.UploadedAt))
            .ToListAsync(cancellationToken);
        var history = await dbContext.Set<ServiceRequestStatusHistory>().AsNoTracking()
            .Where(item => item.ServiceRequestId == id)
            .OrderBy(item => item.ChangedAt).ThenBy(item => item.Id)
            .Select(item => new SubmissionStatusHistoryDto(
                item.Id,
                item.PreviousBusinessStatus,
                item.NewBusinessStatus,
                item.ChangedAt,
                item.ReviewerSubject,
                item.ReviewerDisplaySnapshot,
                item.Reason))
            .ToListAsync(cancellationToken);

        return new ServiceRequestDetailDto(
            row.Id,
            row.ReferenceCode,
            row.DepartmentId,
            row.ServiceId,
            serviceTitle,
            row.RequesterName,
            row.Email,
            row.Phone,
            row.Organization,
            row.RequestTitle,
            row.DetailedDescription,
            row.PreferredTimeline,
            row.BudgetRange,
            row.BusinessStatus!,
            row.WorkflowVersion,
            row.PrivacyConsentAt,
            row.PrivacyPolicyVersion,
            row.CreatedAt,
            attachments,
            history);
    }

    public async Task<ServiceOperationResult<SubmissionFileDownload>> OpenServiceRequestAttachmentAsync(
        Guid id,
        Guid attachmentId,
        Guid? departmentScopeId,
        CancellationToken cancellationToken)
    {
        var visible = await VisibleServiceRequests(departmentScopeId).AnyAsync(item => item.Id == id, cancellationToken);
        var attachment = visible
            ? await dbContext.Set<ServiceRequestAttachment>().AsNoTracking()
                .Where(item =>
                    item.Id == attachmentId
                    && item.ServiceRequestId == id
                    && item.ScanStatus == FileScanStatuses.Clean)
                .SingleOrDefaultAsync(cancellationToken)
            : null;
        if (attachment is null)
        {
            return NotFound();
        }

        return await OpenAsync(
            attachment.StorageKey,
            attachment.ContentType,
            attachment.OriginalFilename,
            attachment.SizeBytes,
            cancellationToken);
    }

    public async Task<SubmissionPage<MeetingBookingListItemDto>> ListMeetingBookingsAsync(
        SubmissionListQuery query,
        CancellationToken cancellationToken)
    {
        var source = VisibleMeetingBookings();
        if (query.Status is not null)
        {
            source = source.Where(row => row.BusinessStatus == query.Status);
        }

        if (query.From is { } from)
        {
            source = source.Where(row => row.CreatedAt >= from);
        }

        if (query.To is { } to)
        {
            source = source.Where(row => row.CreatedAt < to);
        }

        var total = await source.CountAsync(cancellationToken);
        var items = await (
                from row in source.OrderByDescending(row => row.CreatedAt).ThenBy(row => row.Id)
                    .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
                join type in dbContext.Set<MeetingType>().AsNoTracking()
                    on row.MeetingTypeId equals type.Id into types
                from type in types.DefaultIfEmpty()
                orderby row.CreatedAt descending, row.Id
                select new MeetingBookingListItemDto(
                    row.Id,
                    row.ReferenceCode,
                    row.RequesterName,
                    row.Email,
                    row.Topic,
                    type == null ? null : type.Name,
                    row.ScheduledDate,
                    row.StartTime,
                    row.DurationMinutes,
                    row.BusinessStatus!,
                    row.CreatedAt))
            .ToListAsync(cancellationToken);
        return new SubmissionPage<MeetingBookingListItemDto>(query.Page, query.PageSize, total, items);
    }

    public async Task<MeetingBookingDetailDto?> GetMeetingBookingAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await VisibleMeetingBookings().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (row is null)
        {
            return null;
        }

        var type = await dbContext.Set<MeetingType>().AsNoTracking()
            .Where(item => item.Id == row.MeetingTypeId)
            .Select(item => new { item.Code, item.Name })
            .SingleOrDefaultAsync(cancellationToken);
        var history = await dbContext.Set<MeetingBookingStatusHistory>().AsNoTracking()
            .Where(item => item.MeetingBookingId == id)
            .OrderBy(item => item.ChangedAt).ThenBy(item => item.Id)
            .Select(item => new SubmissionStatusHistoryDto(
                item.Id,
                item.PreviousBusinessStatus,
                item.NewBusinessStatus,
                item.ChangedAt,
                item.ReviewerSubject,
                item.ReviewerDisplaySnapshot,
                item.Reason))
            .ToListAsync(cancellationToken);

        return new MeetingBookingDetailDto(
            row.Id,
            row.ReferenceCode,
            row.RequesterName,
            row.Email,
            row.Topic,
            row.Notes,
            row.MeetingTypeId,
            type?.Code,
            type?.Name,
            row.ServiceRequestId,
            row.DurationMinutes,
            row.ScheduledDate,
            row.StartTime,
            row.BusinessStatus!,
            row.PrivacyConsentAt,
            row.PrivacyPolicyVersion,
            row.CreatedAt,
            history);
    }

    /// <summary>
    /// Career applications have no department column of their own; a department-scoped reviewer is restricted to
    /// applications against opportunities owned by their department.
    /// </summary>
    private IQueryable<CareerApplication> VisibleCareerApplications(Guid? departmentScopeId = null)
    {
        var source = dbContext.Set<CareerApplication>().AsNoTracking()
            .Where(row => row.SecurityStatus == SubmissionSecurityStatuses.Clean && row.BusinessStatus != null);
        if (departmentScopeId is { } departmentId)
        {
            var scopedOpportunityIds = dbContext.Set<CareerOpportunity>().AsNoTracking()
                .Where(opportunity => opportunity.DepartmentId == departmentId)
                .Select(opportunity => opportunity.Id);
            source = source.Where(row => scopedOpportunityIds.Contains(row.OpportunityId));
        }

        return source;
    }

    private IQueryable<ServiceRequest> VisibleServiceRequests(Guid? departmentScopeId = null)
    {
        var source = dbContext.Set<ServiceRequest>().AsNoTracking()
            .Where(row => row.SecurityStatus == SubmissionSecurityStatuses.Clean && row.BusinessStatus != null);
        if (departmentScopeId is { } departmentId)
        {
            source = source.Where(row => row.DepartmentId == departmentId);
        }

        return source;
    }

    private IQueryable<MeetingBooking> VisibleMeetingBookings() =>
        dbContext.Set<MeetingBooking>().AsNoTracking()
            .Where(row => row.SecurityStatus == SubmissionSecurityStatuses.Clean && row.BusinessStatus != null);

    private async Task<ServiceOperationResult<SubmissionFileDownload>> OpenAsync(
        string storageKey,
        string contentType,
        string fileName,
        long sizeBytes,
        CancellationToken cancellationToken)
    {
        try
        {
            var stream = await objectStore.OpenReadAsync(SubmissionFileStorage.Container, storageKey, cancellationToken);
            return ServiceOperationResult<SubmissionFileDownload>.Success(
                new SubmissionFileDownload(stream, contentType, fileName, sizeBytes));
        }
        catch (FileStorageNotFoundException)
        {
            return NotFound();
        }
        catch (FileStorageUnavailableException)
        {
            return ServiceOperationResult<SubmissionFileDownload>.Failure(
                ServiceOperationError.DependencyUnavailable,
                SubmissionReviewErrorCodes.DependencyUnavailable);
        }
    }

    private static ServiceOperationResult<SubmissionFileDownload> NotFound() =>
        ServiceOperationResult<SubmissionFileDownload>.Failure(
            ServiceOperationError.NotFound,
            SubmissionReviewErrorCodes.NotFound);
}
