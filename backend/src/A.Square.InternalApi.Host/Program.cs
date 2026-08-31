using System.Text.Encodings.Web;
using System.Text.Json.Serialization;
using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Host;
using A.Square.InternalApi.Modules.ContentGovernance.Api;
using A.Square.InternalApi.Modules.ContentGovernance.Infrastructure;
using A.Square.PublicApi.Modules.Careers.Infrastructure;
using A.Square.PublicApi.Modules.CompanyContent.Infrastructure;
using A.Square.PublicApi.Modules.ContentGovernance.Infrastructure;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Portfolio.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using A.Square.InternalApi.Modules.Careers.Api;
using A.Square.InternalApi.Modules.Careers.Application;
using A.Square.InternalApi.Modules.Departments.Application;
using A.Square.PublicApi.Persistence;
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
builder.Services.AddInternalAuthorization();
builder.Services.AddAuthorizationBuilder().SetFallbackPolicy(
    new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentActorAccessor, HttpContextCurrentActorAccessor>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddCompanyContentInfrastructure();
builder.Services.AddDepartmentsInfrastructure();
builder.Services.AddContentGovernanceInfrastructure();
builder.Services.AddContentGovernanceManagement();
builder.Services.AddPortfolioInfrastructure();
builder.Services.AddCareersInfrastructure();
builder.Services.AddInternalCareersApplication();
builder.Services.AddInternalDepartmentsApplication();
builder.Services.AddSubmissionsInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddPersistence(builder.Configuration);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Encoder = JavaScriptEncoder.Default;
        options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
    })
    .AddContentGovernanceInternalApi()
    .AddInternalCareersApi()
    .ConfigureApiBehaviorOptions(options =>
        options.InvalidModelStateResponseFactory = InternalApiProblemDetails.InvalidModelState);
builder.Services.AddOpenApi();

var app = builder.Build();
await InternalAuthenticationConfigurationGuard.ThrowIfMissingAsync(app.Services);

app.UseMiddleware<InternalSecurityHeadersMiddleware>();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks(
    "/health/ready",
    new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).AllowAnonymous();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().RequireAuthorization();
}

app.MapControllers();
app.Run();

public partial class Program;
