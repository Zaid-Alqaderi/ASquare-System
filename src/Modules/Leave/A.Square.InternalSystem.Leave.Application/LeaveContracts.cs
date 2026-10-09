using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Leave.Application;

public sealed record LeaveApprovalStepDto(
    Guid Id,
    int StageOrder,
    string Stage,
    string Decision,
    Guid? DecidedByEmployeeId,
    DateTimeOffset? DecidedAt,
    string? Comment);

public sealed record LeaveRequestDetailDto(
    Guid Id,
    Guid EmployeeId,
    Guid? DepartmentId,
    string LeaveType,
    DateOnly StartDate,
    DateOnly EndDate,
    string? Reason,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CancelledAt,
    Guid? CancelledByEmployeeId,
    Guid RowVersion,
    IReadOnlyList<LeaveApprovalStepDto> ApprovalSteps,
    bool CanResubmit,
    bool CanCancel,
    bool CanDecide);

public sealed record LeaveRequestSummaryDto(
    Guid Id,
    Guid EmployeeId,
    Guid? DepartmentId,
    string LeaveType,
    DateOnly StartDate,
    DateOnly EndDate,
    string Status,
    DateTimeOffset CreatedAt);

public sealed record LeaveListQuery(string Scope, int Page, int PageSize);

public sealed record LeaveListResult(IReadOnlyList<LeaveRequestSummaryDto> Items, int Page, int PageSize, int TotalCount);

public sealed record LeaveCreateDocument(string LeaveType, DateOnly StartDate, DateOnly EndDate, string? Reason);

public sealed record LeaveResubmitDocument(Guid RowVersion, string LeaveType, DateOnly StartDate, DateOnly EndDate, string? Reason);

public sealed record LeaveDecisionDocument(Guid RowVersion, string Decision, string? Comment);

public sealed record LeaveCancelDocument(Guid RowVersion);

public abstract record LeaveCreateResult
{
    public sealed record Success(LeaveRequestDetailDto Request) : LeaveCreateResult;
    public sealed record ValidationFailed(string Detail) : LeaveCreateResult;
    public sealed record Denied : LeaveCreateResult;
}

public abstract record LeaveDecisionResult
{
    public sealed record Success(LeaveRequestDetailDto Request) : LeaveDecisionResult;
    public sealed record ValidationFailed(string Detail) : LeaveDecisionResult;
    public sealed record NotFound : LeaveDecisionResult;
    public sealed record Denied : LeaveDecisionResult;
    public sealed record ConcurrencyConflict : LeaveDecisionResult;
}

public abstract record LeaveResubmitResult
{
    public sealed record Success(LeaveRequestDetailDto Request) : LeaveResubmitResult;
    public sealed record ValidationFailed(string Detail) : LeaveResubmitResult;
    public sealed record NotFound : LeaveResubmitResult;
    public sealed record Denied : LeaveResubmitResult;
    public sealed record ConcurrencyConflict : LeaveResubmitResult;
}

public abstract record LeaveCancelResult
{
    public sealed record Success(LeaveRequestDetailDto Request) : LeaveCancelResult;
    public sealed record ValidationFailed(string Detail) : LeaveCancelResult;
    public sealed record NotFound : LeaveCancelResult;
    public sealed record Denied : LeaveCancelResult;
    public sealed record ConcurrencyConflict : LeaveCancelResult;
}

public abstract record LeaveGetResult
{
    public sealed record Success(LeaveRequestDetailDto Request) : LeaveGetResult;
    public sealed record NotFound : LeaveGetResult;
}

/// <summary>One employee's availability on one date, per the reusable availability capability (spec §16).</summary>
public sealed record LeaveAvailabilityEntryDto(Guid EmployeeId, bool IsOnLeave, DateOnly? LeaveEndDate);

public sealed record LeaveAvailabilityResult(IReadOnlyList<LeaveAvailabilityEntryDto> Entries);

public interface ILeaveQueryService
{
    Task<LeaveListResult> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        LeaveListQuery query,
        CancellationToken cancellationToken = default);

    Task<LeaveGetResult> GetByIdAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid leaveRequestId,
        CancellationToken cancellationToken = default);
}

public interface ILeaveCommandService
{
    Task<LeaveCreateResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        LeaveCreateDocument document,
        CancellationToken cancellationToken = default);

    Task<LeaveDecisionResult> DecideAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid leaveRequestId,
        LeaveDecisionDocument document,
        CancellationToken cancellationToken = default);

    Task<LeaveResubmitResult> ResubmitAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid leaveRequestId,
        LeaveResubmitDocument document,
        CancellationToken cancellationToken = default);

    Task<LeaveCancelResult> CancelAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid leaveRequestId,
        LeaveCancelDocument document,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Reusable system-level availability capability (spec §16): the Leave module is the single source of truth, and
/// other modules consume this instead of duplicating vacation state.
/// </summary>
public interface ILeaveAvailabilityQueryService
{
    Task<LeaveAvailabilityResult> GetAvailabilityAsync(
        IReadOnlyCollection<Guid> employeeIds,
        DateOnly date,
        CancellationToken cancellationToken = default);
}
