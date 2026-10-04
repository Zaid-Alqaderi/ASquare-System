using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Chat.Application;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Host;

/// <summary>
/// Every <c>Active</c> employee may use Chat (D-028, D-030). The check is employment status only: it resolves the
/// request identity to an employee through <see cref="ICurrentEmployeeContextResolver"/>, which returns a context
/// only for an Active employee. No role code and no Identity permission is involved.
/// </summary>
internal sealed class ChatUseAuthorizationHandler(
    IExternalRequestIdentityAccessor identityAccessor,
    ICurrentEmployeeContextResolver employeeResolver) : AuthorizationHandler<ChatUseRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ChatUseRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated is not true)
        {
            return;
        }

        var identity = await identityAccessor.ReadAsync();
        if (!identity.IsAuthenticated)
        {
            return;
        }

        var employee = await employeeResolver.ResolveAsync(identity);
        if (employee is not null
            && string.Equals(employee.EmploymentStatus, nameof(Organization.Domain.EmploymentStatus.Active), StringComparison.Ordinal))
        {
            context.Succeed(requirement);
        }
    }
}

internal sealed class ChatUseRequirement : IAuthorizationRequirement;

internal static class ChatUseAuthorizationServiceCollectionExtensions
{
    public static IServiceCollection AddChatUseAuthorization(this IServiceCollection services)
    {
        services.AddScoped<IAuthorizationHandler, ChatUseAuthorizationHandler>();
        services.AddAuthorizationBuilder()
            .AddPolicy(ChatAuthorization.Use, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.AddRequirements(new ChatUseRequirement());
            });
        return services;
    }
}
