using System.Security.Claims;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Chat.Api;

namespace A.Square.InternalSystem.Host;

/// <summary>
/// Resolves EmployeeId once per request from Entra tid+oid via the existing identity-link path
/// and exposes it for Chat rate-limit keys and SignalR <c>IUserIdProvider</c>.
/// </summary>
internal sealed class ChatEmployeeIdentityMiddleware(
    RequestDelegate next,
    IExternalRequestIdentityAccessor identityAccessor,
    ICurrentEmployeeContextResolver employeeResolver)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var identity = await identityAccessor.ReadAsync(context.RequestAborted);
        if (identity.IsAuthenticated
            && !string.IsNullOrWhiteSpace(identity.TenantId)
            && !string.IsNullOrWhiteSpace(identity.SubjectId))
        {
            var employee = await employeeResolver.ResolveAsync(identity, context.RequestAborted);
            if (employee is not null && employee.EmployeeId != Guid.Empty)
            {
                var employeeId = employee.EmployeeId.ToString("D").ToLowerInvariant();
                if (context.User.FindFirst(ChatRequestIdentity.EmployeeIdClaimType) is null)
                {
                    var identityWithEmployee = new ClaimsIdentity(
                        [new Claim(ChatRequestIdentity.EmployeeIdClaimType, employeeId)],
                        authenticationType: "ChatEmployeeIdentity");
                    context.User.AddIdentity(identityWithEmployee);
                }

                context.Items[ChatRequestIdentity.RateLimitPartitionItemKey] = employeeId;
            }
            else
            {
                context.Items[ChatRequestIdentity.RateLimitPartitionItemKey] =
                    ChatRequestIdentity.HashedUnresolvedPartition(identity.TenantId, identity.SubjectId);
            }
        }

        await next(context);
    }
}

internal static class ChatEmployeeIdentityApplicationBuilderExtensions
{
    public static IApplicationBuilder UseChatEmployeeIdentity(this IApplicationBuilder app) =>
        app.UseMiddleware<ChatEmployeeIdentityMiddleware>();
}
