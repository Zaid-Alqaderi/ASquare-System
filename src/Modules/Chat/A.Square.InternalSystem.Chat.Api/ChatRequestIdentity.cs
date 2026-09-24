using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace A.Square.InternalSystem.Chat.Api;

/// <summary>
/// Shared claim / partition-key helpers for Chat HTTP rate limiting and SignalR user ids.
/// </summary>
public static class ChatRequestIdentity
{
    public const string EmployeeIdClaimType = "employee_id";
    public const string RateLimitPartitionItemKey = "asquare.chat.rate-limit-partition";

    public static string UserGroup(Guid employeeId) => $"user:{employeeId:D}";

    public static string? TryGetEmployeeIdValue(ClaimsPrincipal? principal)
    {
        var value = principal?.FindFirst(EmployeeIdClaimType)?.Value;
        return Guid.TryParse(value, out var employeeId) && employeeId != Guid.Empty
            ? employeeId.ToString("D").ToLowerInvariant()
            : null;
    }

    public static string HashedUnresolvedPartition(string tenantId, string objectId)
    {
        var payload = $"{tenantId.Trim().ToLowerInvariant()}:{objectId.Trim().ToLowerInvariant()}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return $"unresolved:{Convert.ToHexString(hash).ToLowerInvariant()}";
    }

    public static string ResolveRateLimitActorKey(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var employee = TryGetEmployeeIdValue(context.User);
        if (employee is not null)
        {
            return employee;
        }

        if (context.Items.TryGetValue(RateLimitPartitionItemKey, out var item)
            && item is string partition
            && !string.IsNullOrWhiteSpace(partition))
        {
            return partition;
        }

        var tid = context.User.FindFirst("tid")?.Value;
        var oid = context.User.FindFirst("oid")?.Value;
        if (Guid.TryParse(tid, out var tenantId)
            && Guid.TryParse(oid, out var objectId)
            && tenantId != Guid.Empty
            && objectId != Guid.Empty)
        {
            return HashedUnresolvedPartition(tenantId.ToString("D"), objectId.ToString("D"));
        }

        return $"anonymous:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
    }
}
