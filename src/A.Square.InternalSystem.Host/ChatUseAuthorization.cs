using System.Security.Claims;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Host;

/// <summary>
/// Succeeds when the authenticated Identity employee has the <c>Chat.Use</c> permission
/// via <see cref="IAuthorizationStore"/>.
/// </summary>
internal sealed class ChatUseAuthorizationHandler(
    IExternalRequestIdentityAccessor identityAccessor,
    IAuthorizationStore authorizationStore) : AuthorizationHandler<ChatUseRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ChatUseRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated is not true)
        {
            return;
        }

        var identityEmployeeId = await ResolveIdentityEmployeeIdAsync(context.User);
        if (identityEmployeeId is null)
        {
            return;
        }

        var permissions = await authorizationStore.ListPermissionNamesAsync(
            identityEmployeeId.Value,
            CancellationToken.None);
        if (permissions.Contains(ChatAuthorization.Use, StringComparer.Ordinal))
        {
            context.Succeed(requirement);
        }
    }

    private async Task<Guid?> ResolveIdentityEmployeeIdAsync(ClaimsPrincipal principal)
    {
        var fromClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? principal.FindFirst("sub")?.Value;
        if (Guid.TryParse(fromClaim, out var claimEmployeeId) && claimEmployeeId != Guid.Empty)
        {
            return claimEmployeeId;
        }

        var identity = await identityAccessor.ReadAsync();
        if (identity.IsAuthenticated
            && Guid.TryParse(identity.SubjectId, out var subjectEmployeeId)
            && subjectEmployeeId != Guid.Empty)
        {
            return subjectEmployeeId;
        }

        return null;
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
