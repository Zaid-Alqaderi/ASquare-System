using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Leave.Domain;

public sealed class LeaveRequest : IOptimisticallyConcurrent
{
    private LeaveRequest()
    {
    }

    private LeaveRequest(
        Guid id,
        Guid employeeId,
        Guid? departmentId,
        string leaveType,
        DateOnly startDate,
        DateOnly endDate,
        string? reason,
        Guid rowVersion,
        DateTimeOffset createdAt)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A leave request id is required.", nameof(id));
        }

        if (employeeId == Guid.Empty)
        {
            throw new ArgumentException("An employee id is required.", nameof(employeeId));
        }

        if (departmentId == Guid.Empty)
        {
            throw new ArgumentException("A department id, when provided, must not be empty.", nameof(departmentId));
        }

        if (!LeaveTypes.All.Contains(leaveType))
        {
            throw new ArgumentException("Unknown leave type.", nameof(leaveType));
        }

        if (endDate < startDate)
        {
            throw new ArgumentException("endDate must not be before startDate.", nameof(endDate));
        }

        if (rowVersion == Guid.Empty)
        {
            throw new ArgumentException("A row version is required.", nameof(rowVersion));
        }

        Id = id;
        EmployeeId = employeeId;
        DepartmentId = departmentId;
        LeaveType = leaveType;
        StartDate = startDate;
        EndDate = endDate;
        Reason = reason;
        RowVersion = rowVersion;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        ApprovalSteps = [];
    }

    /// <summary>
    /// Builds a request and its approval chain. <paramref name="requiredStages"/> is computed by
    /// <c>LeaveAuthorization.ResolveRequiredStages</c> from the submitter's role (spec §3): empty for a CEO's own
    /// request, which is recorded as already Approved via a single self-approved CEO step.
    /// </summary>
    public static LeaveRequest Create(
        Guid id,
        Guid employeeId,
        Guid? departmentId,
        string leaveType,
        DateOnly startDate,
        DateOnly endDate,
        string? reason,
        IReadOnlyList<string> requiredStages,
        Guid rowVersion,
        DateTimeOffset createdAt)
    {
        var request = new LeaveRequest(id, employeeId, departmentId, leaveType, startDate, endDate, reason, rowVersion, createdAt);

        if (requiredStages.Count == 0)
        {
            request.Status = LeaveRequestStatuses.Approved;
            request.ApprovalSteps.Add(LeaveApprovalStep.CreateDecided(
                Guid.NewGuid(),
                id,
                1,
                LeaveApprovalStages.Ceo,
                LeaveApprovalDecisions.Approved,
                employeeId,
                "Self-approved (CEO)",
                createdAt));
            return request;
        }

        for (var index = 0; index < requiredStages.Count; index++)
        {
            request.ApprovalSteps.Add(LeaveApprovalStep.CreatePending(Guid.NewGuid(), id, index + 1, requiredStages[index], createdAt));
        }

        request.Status = LeaveRequestStatuses.PendingStatusFor(requiredStages[0]);
        return request;
    }

    public Guid Id { get; private set; }
    public Guid EmployeeId { get; private set; }
    public Guid? DepartmentId { get; private set; }
    public string LeaveType { get; private set; } = null!;
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public string? Reason { get; private set; }
    public string Status { get; private set; } = null!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public Guid? CancelledByEmployeeId { get; private set; }
    public Guid RowVersion { get; set; }
    public List<LeaveApprovalStep> ApprovalSteps { get; private set; } = null!;

    public bool IsApproved => Status == LeaveRequestStatuses.Approved;

    public LeaveApprovalStep? CurrentStep =>
        ApprovalSteps
            .Where(step => step.Decision == LeaveApprovalDecisions.Pending)
            .OrderBy(step => step.StageOrder)
            .FirstOrDefault();

    public bool TryDecide(Guid deciderEmployeeId, string decision, string? comment, DateTimeOffset now, out string error)
    {
        error = string.Empty;
        var step = CurrentStep;
        if (step is null)
        {
            error = "This leave request has no pending approval stage.";
            return false;
        }

        if (decision != LeaveApprovalDecisions.Approved &&
            decision != LeaveApprovalDecisions.Rejected &&
            decision != LeaveApprovalDecisions.ChangesRequested)
        {
            error = "decision must be Approved, Rejected or ChangesRequested.";
            return false;
        }

        step.Decide(decision, deciderEmployeeId, comment, now);
        UpdatedAt = now;

        if (decision == LeaveApprovalDecisions.Approved)
        {
            var next = ApprovalSteps
                .Where(candidate => candidate.StageOrder > step.StageOrder)
                .OrderBy(candidate => candidate.StageOrder)
                .FirstOrDefault();
            Status = next is null ? LeaveRequestStatuses.Approved : LeaveRequestStatuses.PendingStatusFor(next.Stage);
        }
        else if (decision == LeaveApprovalDecisions.Rejected)
        {
            Status = LeaveRequestStatuses.Rejected;
            foreach (var later in ApprovalSteps.Where(candidate =>
                         candidate.StageOrder > step.StageOrder && candidate.Decision == LeaveApprovalDecisions.Pending))
            {
                later.Skip(now);
            }
        }
        else
        {
            Status = LeaveRequestStatuses.ChangesRequested;
        }

        return true;
    }

    public bool TryResubmit(string leaveType, DateOnly startDate, DateOnly endDate, string? reason, DateTimeOffset now, out string error)
    {
        error = string.Empty;
        if (Status != LeaveRequestStatuses.ChangesRequested)
        {
            error = "Only a request with changes requested can be resubmitted.";
            return false;
        }

        if (!LeaveTypes.All.Contains(leaveType))
        {
            error = "Unknown leave type.";
            return false;
        }

        if (endDate < startDate)
        {
            error = "endDate must not be before startDate.";
            return false;
        }

        var step = ApprovalSteps.SingleOrDefault(candidate => candidate.Decision == LeaveApprovalDecisions.ChangesRequested);
        if (step is null)
        {
            error = "No approval stage is awaiting resubmission.";
            return false;
        }

        LeaveType = leaveType;
        StartDate = startDate;
        EndDate = endDate;
        Reason = reason;
        step.ResetToPending(now);
        Status = LeaveRequestStatuses.PendingStatusFor(step.Stage);
        UpdatedAt = now;
        return true;
    }

    public bool TryCancel(Guid cancelledByEmployeeId, DateTimeOffset now)
    {
        if (Status == LeaveRequestStatuses.Rejected || Status == LeaveRequestStatuses.Cancelled)
        {
            return false;
        }

        Status = LeaveRequestStatuses.Cancelled;
        CancelledAt = now;
        CancelledByEmployeeId = cancelledByEmployeeId;
        UpdatedAt = now;
        return true;
    }

    public bool CoversDate(DateOnly date) => IsApproved && StartDate <= date && date <= EndDate;
}
