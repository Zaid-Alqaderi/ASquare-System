using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Host;
using A.Square.InternalApi.Persistence;
using A.Square.InternalApi.WebsiteIntegration;
using A.Square.InternalApi.Modules.ContentGovernance.Api;
using A.Square.InternalApi.Modules.Careers.Api;
using A.Square.InternalApi.Modules.Chat.Api;
using A.Square.InternalApi.Modules.Chat.Application;
using A.Square.InternalApi.Modules.Chat.Infrastructure;
using A.Square.InternalApi.Modules.Submissions.Api;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        var statusCode = context.ProblemDetails.Status ?? context.HttpContext.Response.StatusCode;
        var errorCode = InternalApiProblemDetails.ErrorCodeFor(statusCode);
        if (errorCode is not null && !context.ProblemDetails.Extensions.ContainsKey("errorCode"))
        {
            context.ProblemDetails.Extensions["errorCode"] = errorCode;
        }

        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
    };
});
builder.Services.AddExceptionHandler<InternalApiExceptionHandler>();
builder.Services.AddHealthChecks();
builder.Services.AddAuthentication();
builder.Services.AddConfiguredEntraAuthentication(builder.Configuration);
builder.Services.AddInternalAuthorization();
builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(
    new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentActorAccessor, HttpContextCurrentActorAccessor>();
builder.Services.AddScoped<IChatActorResolver>(sp =>
    (IChatActorResolver)sp.GetRequiredService<ICurrentActorAccessor>());

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddWebsiteApiIntegration(builder.Configuration);
builder.Services.AddConfiguredSignalRBackplane(builder.Configuration);
builder.Services.AddChatRateLimiting(builder.Configuration);
var internalPersistenceConfigured = builder.Services.AddInternalPersistence(builder.Configuration);
if (internalPersistenceConfigured)
{
    builder.Services
        .AddHealthChecks()
        .AddDbContextCheck<InternalSystemDbContext>(
            name: "internal-postgresql",
            tags: ["ready"]);
    builder.Services.AddInternalChatInfrastructure(builder.Configuration);
}
else
{
    builder.Services.AddSingleton<IChatRepository, UnavailableChatRepository>();
    builder.Services.AddSingleton<IStaffDirectoryQuery, UnavailableStaffDirectoryQuery>();
    builder.Services.AddSingleton<IChatAttachmentService, UnavailableChatAttachmentService>();
    builder.Services.AddSingleton<IChatRealtimeMembership, UnavailableChatRealtimeMembership>();
    builder.Services.AddSingleton<IChatRealtimeAudience, UnavailableChatRealtimeAudience>();
}

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Encoder = JavaScriptEncoder.Default;
        options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
    })
    .AddContentGovernanceInternalApi()
    .AddInternalCareersApi()
    .AddInternalChatApi()
    .AddInternalSubmissionsApi()
    .ConfigureApiBehaviorOptions(options =>
        options.InvalidModelStateResponseFactory = InternalApiProblemDetails.InvalidModelState);
builder.Services.AddOpenApi();

var app = builder.Build();
await InternalAuthenticationConfigurationGuard.ThrowIfMissingAsync(app.Services);
SignalRBackplaneConfigurationGuard.ThrowIfRequired(app.Services);

app.UseMiddleware<InternalSecurityHeadersMiddleware>();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseChatOperationalLimits();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks(
    "/health/ready",
    new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().RequireAuthorization();
}

app.MapControllers();
app.MapGet("/internal", () => Results.Redirect("/internal/index.html"))
    .RequireAuthorization();
app.MapHub<ChatHub>("/hubs/chat", options =>
{
    options.CloseOnAuthenticationExpiration = true;
}).RequireAuthorization(InternalCapabilities.ChatUse);
app.Run();

public partial class Program;
