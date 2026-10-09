using System.Text.Json;
using A.Square.InternalSystem.Leave.Domain;

namespace A.Square.InternalSystem.Leave.Application;

public static class LeaveAuditSnapshots
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public static JsonDocument BuildSafeLeaveSnapshot(LeaveRequest request)
    {
        var payload = new Dictionary<string, object?>
        {
            ["id"] = request.Id,
            ["employee_id"] = request.EmployeeId,
            ["department_id"] = request.DepartmentId,
            ["leave_type"] = request.LeaveType,
            ["start_date"] = request.StartDate.ToString("O"),
            ["end_date"] = request.EndDate.ToString("O"),
            ["status"] = request.Status,
            ["current_stage"] = request.CurrentStep?.Stage,
        };

        return JsonSerializer.SerializeToDocument(payload, SerializerOptions);
    }
}
