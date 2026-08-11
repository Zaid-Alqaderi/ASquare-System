using System.Net;
using A.Square.PublicApi.Modules.Departments.Api;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;

    // Azure App Service terminates TLS in private address space. Kestrel commonly
    // observes these IPv4 addresses as IPv4-mapped IPv6 addresses on Linux.
    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("::ffff:10.0.0.0"), 104));
    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("::ffff:192.168.0.0"), 112));
    options.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("::ffff:172.16.0.0"), 108));
});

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

builder.Services.AddDepartmentsInfrastructure();
builder.Services.AddPersistence(builder.Configuration);

builder.Services
    .AddControllers()
    .AddApplicationPart(typeof(DepartmentsController).Assembly);
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseForwardedHeaders();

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
