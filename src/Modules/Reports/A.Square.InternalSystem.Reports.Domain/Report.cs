using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Reports.Domain;

public sealed class Report : IOptimisticallyConcurrent
{
    private Report() { }

    public Report(Guid id, Guid authorEmployeeId, string title, string body, DateTimeOffset now, Guid rowVersion)
    {
        if (id == Guid.Empty || authorEmployeeId == Guid.Empty || rowVersion == Guid.Empty)
            throw new ArgumentException("Report identifiers must be non-empty.");
        Id = id;
        AuthorEmployeeId = authorEmployeeId;
        Title = title;
        Body = body;
        Status = ReportStatuses.Draft;
        CreatedAt = now;
        UpdatedAt = now;
        RowVersion = rowVersion;
    }

    public Guid Id { get; private set; }
    public Guid AuthorEmployeeId { get; private set; }
    public string Title { get; private set; } = null!;
    public string Body { get; private set; } = null!;
    public string Status { get; private set; } = null!;
    public int SubmissionNumber { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public Guid RowVersion { get; set; }

    public void Edit(string title, string body, DateTimeOffset now)
    {
        if (Status is not (ReportStatuses.Draft or ReportStatuses.Returned))
            throw new InvalidOperationException("Only draft or returned reports can be edited.");
        Title = title;
        Body = body;
        UpdatedAt = now;
    }

    public int Submit(DateTimeOffset now)
    {
        if (Status is not (ReportStatuses.Draft or ReportStatuses.Returned))
            throw new InvalidOperationException("Only draft or returned reports can be submitted.");
        SubmissionNumber = checked(SubmissionNumber + 1);
        Status = ReportStatuses.Submitted;
        SubmittedAt = now;
        CompletedAt = null;
        UpdatedAt = now;
        return SubmissionNumber;
    }

    public void MarkReturned(DateTimeOffset now)
    {
        if (Status != ReportStatuses.Submitted) throw new InvalidOperationException("Report is not submitted.");
        Status = ReportStatuses.Returned;
        CompletedAt = now;
        UpdatedAt = now;
    }

    public void MarkApproved(DateTimeOffset now)
    {
        if (Status != ReportStatuses.Submitted) throw new InvalidOperationException("Report is not submitted.");
        Status = ReportStatuses.Approved;
        CompletedAt = now;
        UpdatedAt = now;
    }

    public int AdvanceCascade(DateTimeOffset now)
    {
        if (Status != ReportStatuses.Submitted)
            throw new InvalidOperationException("Report is not submitted.");
        SubmissionNumber = checked(SubmissionNumber + 1);
        SubmittedAt = now;
        CompletedAt = null;
        UpdatedAt = now;
        return SubmissionNumber;
    }

    public void Touch(DateTimeOffset now) => UpdatedAt = now;
}
