using System.Security.Claims;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Chat.Api;
using A.Square.InternalSystem.Identity.Application;

namespace A.Square.InternalSystem.Host;

/// <summary>
/// Resolves Org EmployeeId once per request from TemporaryHumanJwt / Identity
/// via the existing identity-link path and exposes it for Chat rate-limit keys
/// and SignalR <c>IUserIdProvider</c>.
/// </summary>
internal sealed class ChatEmployeeIdentityMiddleware(
    RequestDelegate next,
    IExternalRequestIdentityAccessor identityAccessor)
{
    // The resolver is scoped (it wraps the request's DbContext), so it must be injected per
    // request here. A constructor parameter would capture one DbContext for the app's lifetime
    // and crash whenever two requests overlap (for example a SignalR poll and send).
    public async Task InvokeAsync(HttpContext context, ICurrentEmployeeContextResolver employeeResolver)
    {
        var identity = await identityAccessor.ReadAsync(context.RequestAborted);
        if (identity.IsAuthenticated && !string.IsNullOrWhiteSpace(identity.SubjectId))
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
                    ChatRequestIdentity.HashedUnresolvedPartition(
                        identity.TenantId ?? identity.Provider ?? HumanAccess.TemporaryProvider,
                        identity.SubjectId);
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
