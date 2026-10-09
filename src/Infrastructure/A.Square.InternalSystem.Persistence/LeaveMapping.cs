using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Leave.Application;
using A.Square.InternalSystem.Leave.Domain;

namespace A.Square.InternalSystem.Persistence;

internal static class LeaveMapping
{
    public static LeaveRequestDetailDto MapDetail(LeaveRequest request, CurrentEmployeeAuthorizationContext caller)
    {
        var currentStep = request.CurrentStep;
        var canDecide = currentStep is not null &&
            caller.EmployeeId != request.EmployeeId &&
            LeaveAuthorization.CanDecideStage(caller, request.DepartmentId, currentStep.Stage);
        var canResubmit = caller.EmployeeId == request.EmployeeId && request.Status == LeaveRequestStatuses.ChangesRequested;
        var canCancel = LeaveAuthorization.CanCancel(caller, request.EmployeeId) &&
            request.Status != LeaveRequestStatuses.Rejected &&
            request.Status != LeaveRequestStatuses.Cancelled;

        return new LeaveRequestDetailDto(
            request.Id,
            request.EmployeeId,
            request.DepartmentId,
            request.LeaveType,
            request.StartDate,
            request.EndDate,
            request.Reason,
            request.Status,
            request.CreatedAt,
            request.UpdatedAt,
            request.CancelledAt,
            request.CancelledByEmployeeId,
            request.RowVersion,
            request.ApprovalSteps
                .OrderBy(step => step.StageOrder)
                .Select(step => new LeaveApprovalStepDto(
                    step.Id,
                    step.StageOrder,
                    step.Stage,
                    step.Decision,
                    step.DecidedByEmployeeId,
                    step.DecidedAt,
                    step.Comment))
                .ToArray(),
            canResubmit,
            canCancel,
            canDecide);
    }

    public static LeaveRequestSummaryDto MapSummary(LeaveRequest request) =>
        new(
            request.Id,
            request.EmployeeId,
            request.DepartmentId,
            request.LeaveType,
            request.StartDate,
            request.EndDate,
            request.Status,
            request.CreatedAt);
}
