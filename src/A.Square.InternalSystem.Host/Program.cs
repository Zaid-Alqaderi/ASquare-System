using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Authorization;
using A.Square.InternalSystem.BusinessFeatures;
using A.Square.InternalSystem.Chat.Api;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Infrastructure;
using A.Square.InternalSystem.Host;
using A.Square.InternalSystem.Organization.Api;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.WebsiteIntegration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddProblemDetails();
builder.Services.AddInternalPersistence(builder.Configuration);
builder.Services.AddOrganizationModule();
builder.Services.AddInternalAuthorization();
builder.Services.AddWebsiteApiIntegration(builder.Configuration);
builder.Services.AddInternalChatInfrastructure(builder.Configuration);
builder.Services.AddChatRateLimiting(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentActorAccessor, MainCurrentActorAccessor>();
builder.Services.AddScoped<IChatActorResolver, MainChatActorResolver>();
builder.Services.AddScoped<IExternalRequestIdentityAccessor, HttpContextExternalRequestIdentityAccessor>();
if (!builder.Services.AddConfiguredEntraAuthentication(builder.Configuration))
{
    builder.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = "InternalUnavailable";
            options.DefaultChallengeScheme = "InternalUnavailable";
        })
        .AddScheme<AuthenticationSchemeOptions, UnavailableAuthenticationHandler>(
            "InternalUnavailable",
            _ => { });
}
builder.Services.AddControllers()
    .AddBusinessFeaturesApi()
    .AddInternalChatApi();

var app = builder.Build();

app.UseExceptionHandler();
app.UseChatHubBearerRedaction();
app.UseAuthentication();
app.UseChatEmployeeIdentity();
app.UseRateLimiter();
app.UseAuthorization();
app.UseChatOperationalLimits();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(InternalPersistenceExtensions.ReadyHealthCheckTag),
});
app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat").RequireAuthorization(InternalCapabilities.ChatUse);

app.Run();

public partial class Program;
