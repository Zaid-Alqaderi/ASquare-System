namespace A.Square.InternalSystem.Leave.Domain;

/// <summary>One stage of a leave request's approval chain (spec §4's "Approval Progress" history).</summary>
public sealed class LeaveApprovalStep
{
    private LeaveApprovalStep()
    {
    }

    private LeaveApprovalStep(
        Guid id,
        Guid leaveRequestId,
        int stageOrder,
        string stage,
        string decision,
        Guid? decidedByEmployeeId,
        DateTimeOffset? decidedAt,
        string? comment,
        DateTimeOffset createdAt)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A leave approval step id is required.", nameof(id));
        }

        if (leaveRequestId == Guid.Empty)
        {
            throw new ArgumentException("A leave request id is required.", nameof(leaveRequestId));
        }

        if (!LeaveApprovalStages.All.Contains(stage))
        {
            throw new ArgumentException("Unknown approval stage.", nameof(stage));
        }

        if (!LeaveApprovalDecisions.All.Contains(decision))
        {
            throw new ArgumentException("Unknown approval decision.", nameof(decision));
        }

        Id = id;
        LeaveRequestId = leaveRequestId;
        StageOrder = stageOrder;
        Stage = stage;
        Decision = decision;
        DecidedByEmployeeId = decidedByEmployeeId;
        DecidedAt = decidedAt;
        Comment = comment;
        CreatedAt = createdAt;
    }

    public static LeaveApprovalStep CreatePending(Guid id, Guid leaveRequestId, int stageOrder, string stage, DateTimeOffset createdAt) =>
        new(id, leaveRequestId, stageOrder, stage, LeaveApprovalDecisions.Pending, null, null, null, createdAt);

    public static LeaveApprovalStep CreateDecided(
        Guid id,
        Guid leaveRequestId,
        int stageOrder,
        string stage,
        string decision,
        Guid decidedByEmployeeId,
        string? comment,
        DateTimeOffset decidedAt) =>
        new(id, leaveRequestId, stageOrder, stage, decision, decidedByEmployeeId, decidedAt, comment, decidedAt);

    public Guid Id { get; private set; }
    public Guid LeaveRequestId { get; private set; }
    public int StageOrder { get; private set; }
    public string Stage { get; private set; } = null!;
    public string Decision { get; private set; } = null!;
    public Guid? DecidedByEmployeeId { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public string? Comment { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public LeaveRequest LeaveRequest { get; private set; } = null!;

    public void Decide(string decision, Guid deciderEmployeeId, string? comment, DateTimeOffset now)
    {
        if (!LeaveApprovalDecisions.All.Contains(decision) || decision == LeaveApprovalDecisions.Pending)
        {
            throw new ArgumentException("A decision must be Approved, Rejected or ChangesRequested.", nameof(decision));
        }

        Decision = decision;
        DecidedByEmployeeId = deciderEmployeeId;
        DecidedAt = now;
        Comment = comment;
    }

    public void Skip(DateTimeOffset now)
    {
        Decision = LeaveApprovalDecisions.Skipped;
        DecidedAt = now;
    }

    public void ResetToPending(DateTimeOffset now)
    {
        Decision = LeaveApprovalDecisions.Pending;
        DecidedByEmployeeId = null;
        DecidedAt = null;
        Comment = null;
    }
}
