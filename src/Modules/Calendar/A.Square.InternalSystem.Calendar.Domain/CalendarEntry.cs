using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Calendar.Domain;

public sealed class CalendarEntry : IOptimisticallyConcurrent
{
    private CalendarEntry()
    {
    }

    public CalendarEntry(
        Guid id,
        string entryType,
        string title,
        string? description,
        string? projectScope,
        Guid? departmentId,
        string? clientNameSnapshot,
        bool isAllDay,
        DateOnly? startDate,
        DateOnly? endDate,
        DateTimeOffset? startsAt,
        DateTimeOffset? endsAt,
        string? timeZoneId,
        string locationType,
        string? locationText,
        string? onlineMeetingUrl,
        string status,
        Guid createdByEmployeeId,
        Guid? cancelledByEmployeeId,
        DateTimeOffset? cancelledAt,
        Guid? archivedByEmployeeId,
        DateTimeOffset? archivedAt,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt,
        Guid rowVersion)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("An entry id is required.", nameof(id));
        }

        if (createdByEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("A creator employee id is required.", nameof(createdByEmployeeId));
        }

        if (rowVersion == Guid.Empty)
        {
            throw new ArgumentException("A row version is required.", nameof(rowVersion));
        }

        Id = id;
        EntryType = entryType;
        Title = title;
        Description = description;
        ProjectScope = projectScope;
        DepartmentId = departmentId;
        ClientNameSnapshot = clientNameSnapshot;
        IsAllDay = isAllDay;
        StartDate = startDate;
        EndDate = endDate;
        StartsAt = startsAt;
        EndsAt = endsAt;
        TimeZoneId = timeZoneId;
        LocationType = locationType;
        LocationText = locationText;
        OnlineMeetingUrl = onlineMeetingUrl;
        Status = status;
        CreatedByEmployeeId = createdByEmployeeId;
        CancelledByEmployeeId = cancelledByEmployeeId;
        CancelledAt = cancelledAt;
        ArchivedByEmployeeId = archivedByEmployeeId;
        ArchivedAt = archivedAt;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        RowVersion = rowVersion;
    }

    public Guid Id { get; private set; }
    public string EntryType { get; private set; } = null!;
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public string? ProjectScope { get; private set; }
    public Guid? DepartmentId { get; private set; }
    public string? ClientNameSnapshot { get; set; }
    public bool IsAllDay { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public string? TimeZoneId { get; set; }
    public string LocationType { get; set; } = null!;
    public string? LocationText { get; set; }
    public string? OnlineMeetingUrl { get; set; }
    public string Status { get; set; } = null!;
    public Guid CreatedByEmployeeId { get; private set; }
    public Guid? CancelledByEmployeeId { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public Guid? ArchivedByEmployeeId { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid RowVersion { get; set; }
}
