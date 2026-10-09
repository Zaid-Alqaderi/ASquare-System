using System.Text.Json;
using A.Square.InternalSystem.Leave.Application;
using A.Square.InternalSystem.Leave.Domain;

namespace A.Square.InternalSystem.Leave.Api;

internal static class LeaveBodyJsonParser
{
    public static bool TryParseCreate(JsonElement root, out LeaveCreateDocument? document, out string error)
    {
        document = null;
        if (!LeaveJsonStrictObjectParser.TryValidateObject(root, LeaveJsonPropertyAllowlists.CreateBody, "create body", out var seen, out error))
        {
            return false;
        }

        if (!TryParseLeaveType(root, seen, out var leaveType, out error) ||
            !LeaveJsonStrictObjectParser.TryParseRequiredDate(root, "startDate", seen, out var startDate, out error) ||
            !LeaveJsonStrictObjectParser.TryParseRequiredDate(root, "endDate", seen, out var endDate, out error) ||
            !LeaveJsonStrictObjectParser.TryParseOptionalString(root, "reason", seen, out var reason, out error))
        {
            return false;
        }

        if (endDate < startDate)
        {
            error = "endDate must not be before startDate.";
            return false;
        }

        if (reason is { Length: > LeaveFieldNormalization.MaxReasonLength })
        {
            error = $"reason must be at most {LeaveFieldNormalization.MaxReasonLength} characters.";
            return false;
        }

        document = new LeaveCreateDocument(leaveType!, startDate, endDate, reason);
        return true;
    }

    public static bool TryParseResubmit(JsonElement root, out LeaveResubmitDocument? document, out string error)
    {
        document = null;
        if (!LeaveJsonStrictObjectParser.TryValidateObject(root, LeaveJsonPropertyAllowlists.ResubmitBody, "resubmit body", out var seen, out error))
        {
            return false;
        }

        if (!LeaveJsonStrictObjectParser.TryParseRowVersion(root, seen, out var rowVersion, out error) ||
            !TryParseLeaveType(root, seen, out var leaveType, out error) ||
            !LeaveJsonStrictObjectParser.TryParseRequiredDate(root, "startDate", seen, out var startDate, out error) ||
            !LeaveJsonStrictObjectParser.TryParseRequiredDate(root, "endDate", seen, out var endDate, out error) ||
            !LeaveJsonStrictObjectParser.TryParseOptionalString(root, "reason", seen, out var reason, out error))
        {
            return false;
        }

        if (endDate < startDate)
        {
            error = "endDate must not be before startDate.";
            return false;
        }

        document = new LeaveResubmitDocument(rowVersion, leaveType!, startDate, endDate, reason);
        return true;
    }

    public static bool TryParseDecision(JsonElement root, out LeaveDecisionDocument? document, out string error)
    {
        document = null;
        if (!LeaveJsonStrictObjectParser.TryValidateObject(root, LeaveJsonPropertyAllowlists.DecisionBody, "decision body", out var seen, out error))
        {
            return false;
        }

        if (!LeaveJsonStrictObjectParser.TryParseRowVersion(root, seen, out var rowVersion, out error) ||
            !LeaveJsonStrictObjectParser.TryParseRequiredString(root, "decision", seen, out var decision, out error) ||
            !LeaveJsonStrictObjectParser.TryParseOptionalString(root, "comment", seen, out var comment, out error))
        {
            return false;
        }

        if (decision != LeaveApprovalDecisions.Approved &&
            decision != LeaveApprovalDecisions.Rejected &&
            decision != LeaveApprovalDecisions.ChangesRequested)
        {
            error = "decision must be Approved, Rejected or ChangesRequested.";
            return false;
        }

        document = new LeaveDecisionDocument(rowVersion, decision, comment);
        return true;
    }

    public static bool TryParseCancel(JsonElement root, out Guid rowVersion, out string error)
    {
        rowVersion = Guid.Empty;
        if (!LeaveJsonStrictObjectParser.TryValidateObject(root, LeaveJsonPropertyAllowlists.CancelBody, "cancel body", out var seen, out error))
        {
            return false;
        }

        return LeaveJsonStrictObjectParser.TryParseRowVersion(root, seen, out rowVersion, out error);
    }

    private static bool TryParseLeaveType(JsonElement root, HashSet<string> seen, out string? leaveType, out string error)
    {
        if (!LeaveJsonStrictObjectParser.TryParseRequiredString(root, "leaveType", seen, out leaveType, out error))
        {
            return false;
        }

        if (leaveType is null || !LeaveTypes.All.Contains(leaveType))
        {
            error = "leaveType must be one of Annual, Sick, Unpaid, Other.";
            return false;
        }

        return true;
    }
}
