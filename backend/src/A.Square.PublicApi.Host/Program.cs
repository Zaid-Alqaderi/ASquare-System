using A.Square.PublicApi.Modules.Careers.Api;
using A.Square.PublicApi.Modules.Careers.Infrastructure;
using A.Square.PublicApi.Modules.CompanyContent.Api;
using A.Square.PublicApi.Modules.CompanyContent.Infrastructure;
using A.Square.PublicApi.Modules.ContentGovernance.Infrastructure;
using A.Square.PublicApi.Modules.Departments.Api;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Portfolio.Api;
using A.Square.PublicApi.Modules.Portfolio.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Api;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;

A.Square.PublicApi.Host.ForwardedHeadersHostSwitchGuard.ThrowIfEnabled();

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
    A.Square.PublicApi.Host.ForwardedHeadersConfiguration.Apply(options, builder.Configuration));

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        var problemDetails = context.ProblemDetails;
        var statusCode = problemDetails.Status ?? context.HttpContext.Response.StatusCode;

        context.HttpContext.Response.Headers.CacheControl = "no-store";

        if (!problemDetails.Extensions.ContainsKey("errorCode"))
        {
            var errorCode = statusCode switch
            {
                StatusCodes.Status400BadRequest => A.Square.PublicApi.Host.PublicApiErrorCodes.Validation,
                StatusCodes.Status404NotFound => A.Square.PublicApi.Host.PublicApiErrorCodes.NotFound,
                StatusCodes.Status500InternalServerError => A.Square.PublicApi.Host.PublicApiErrorCodes.Unexpected,
                StatusCodes.Status503ServiceUnavailable => A.Square.PublicApi.Host.PublicApiErrorCodes.DependencyUnavailable,
                _ => null,
            };

            if (errorCode is not null)
            {
                problemDetails.Extensions["errorCode"] = errorCode;
            }
        }

        problemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
    };
});
builder.Services.AddExceptionHandler<A.Square.PublicApi.Host.GlobalExceptionHandler>();
builder.Services.AddHealthChecks();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddCompanyContentInfrastructure();
builder.Services.AddDepartmentsInfrastructure();
builder.Services.AddContentGovernanceInfrastructure();
builder.Services.AddPortfolioInfrastructure();
builder.Services.AddCareersInfrastructure();
builder.Services.AddSubmissionsInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddPersistence(builder.Configuration);

builder.Services
    .AddControllers()
    .AddApplicationPart(typeof(SiteController).Assembly)
    .AddApplicationPart(typeof(DepartmentsController).Assembly)
    .AddApplicationPart(typeof(PortfolioController).Assembly)
    .AddApplicationPart(typeof(CareerOpportunitiesController).Assembly)
    .AddApplicationPart(typeof(SubmissionsApiAssemblyMarker).Assembly);
builder.Services.AddOpenApi();

var app = builder.Build();

var forwardedHeadersOptions = app.Services
    .GetRequiredService<Microsoft.Extensions.Options.IOptions<ForwardedHeadersOptions>>()
    .Value;
if (forwardedHeadersOptions.KnownProxies.Count > 0
    || forwardedHeadersOptions.KnownIPNetworks.Count > 0)
{
    app.UseForwardedHeaders();
}

app.UseMiddleware<A.Square.PublicApi.Host.SecurityHeadersMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapHealthChecks(
    "/health/live",
    new HealthCheckOptions { Predicate = _ => false });

app.MapHealthChecks(
    "/health/ready",
    new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });

app.MapControllers();

app.Run();

public partial class Program;
