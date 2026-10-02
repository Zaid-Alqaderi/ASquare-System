namespace A.Square.InternalSystem.Reports.Domain;

public sealed class ReportRecipient
{
    private ReportRecipient() { }

    public ReportRecipient(Guid id, Guid reportId, int submissionNumber, Guid reviewerEmployeeId, string recipientKind, DateTimeOffset assignedAt)
    {
        if (id == Guid.Empty || reportId == Guid.Empty || reviewerEmployeeId == Guid.Empty || submissionNumber < 1)
            throw new ArgumentException("Report recipient values are invalid.");
        if (!ReportRecipientKinds.All.Contains(recipientKind)) throw new ArgumentException("Recipient kind is invalid.");
        Id = id;
        ReportId = reportId;
        SubmissionNumber = submissionNumber;
        ReviewerEmployeeId = reviewerEmployeeId;
        RecipientKind = recipientKind;
        Decision = ReportDecisions.Pending;
        AssignedAt = assignedAt;
    }

    public Guid Id { get; private set; }
    public Guid ReportId { get; private set; }
    public int SubmissionNumber { get; private set; }
    public Guid ReviewerEmployeeId { get; private set; }
    public string RecipientKind { get; private set; } = null!;
    public string Decision { get; private set; } = null!;
    public string? Comment { get; private set; }
    public DateTimeOffset AssignedAt { get; private set; }
    public DateTimeOffset? ReviewedAt { get; private set; }

    public void Review(string decision, string? comment, DateTimeOffset now)
    {
        if (Decision != ReportDecisions.Pending) throw new InvalidOperationException("This recipient already reviewed the report.");
        if (decision is not (ReportDecisions.Approved or ReportDecisions.Returned)) throw new ArgumentException("Decision is invalid.");
        Decision = decision;
        Comment = comment;
        ReviewedAt = now;
    }
}
