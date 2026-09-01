using A.Square.InternalSystem.Host;
using A.Square.InternalSystem.Modules.Employment.Api;
using A.Square.InternalSystem.Modules.Employment.Infrastructure;
using A.Square.InternalSystem.Modules.Files.Api;
using A.Square.InternalSystem.Modules.Files.Infrastructure;
using A.Square.InternalSystem.Modules.Tasks.Api;
using A.Square.InternalSystem.Modules.Tasks.Infrastructure;
using A.Square.InternalSystem.Modules.Vendors.Api;
using A.Square.InternalSystem.Modules.Vendors.Infrastructure;
using A.Square.InternalSystem.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http.Features;

var builder = WebApplication.CreateBuilder(args);

if (!builder.Environment.IsDevelopment()
    && builder.Configuration.GetValue<bool>("Authentication:AllowDevelopmentHeaderIdentity"))
{
    throw new InvalidOperationException(
        "The development employee identity header cannot be enabled outside Development.");
}

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
    };
});
builder.Services.AddExceptionHandler<InternalSystemExceptionHandler>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<InternalEmployeeIdentityHandoff>();
builder.Services.AddSingleton<IEmployeeIdentityHandoff>(provider => provider.GetRequiredService<InternalEmployeeIdentityHandoff>());
builder.Services.AddSingleton<ITaskEmployeeIdentityHandoff>(provider => provider.GetRequiredService<InternalEmployeeIdentityHandoff>());
builder.Services.AddSingleton<IEmploymentEmployeeIdentityHandoff>(provider => provider.GetRequiredService<InternalEmployeeIdentityHandoff>());
builder.Services.AddSingleton<IVendorEmployeeIdentityHandoff>(provider => provider.GetRequiredService<InternalEmployeeIdentityHandoff>());
builder.Services.AddFilesInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddTasksInfrastructure(builder.Configuration);
builder.Services.AddEmploymentInfrastructure(builder.Configuration);
builder.Services.AddVendorsInfrastructure(builder.Configuration);
builder.Services.AddInternalSystemPersistence(builder.Configuration);

var maxFileSize = builder.Configuration.GetValue<long?>("FileStorage:MaxFileSizeBytes")
    ?? 100 * 1024 * 1024;
builder.Services.Configure<FormOptions>(options =>
{
    // This is a technical request-envelope ceiling. The product requirements do not define a business limit.
    options.MultipartBodyLengthLimit = checked(maxFileSize + 1 * 1024 * 1024);
});

builder.Services
    .AddControllers()
    .AddApplicationPart(typeof(FilesController).Assembly)
    .AddApplicationPart(typeof(TasksController).Assembly)
    .AddApplicationPart(typeof(EmploymentController).Assembly)
    .AddApplicationPart(typeof(VendorsController).Assembly);
builder.Services.AddOpenApi();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapControllers();

app.Run();

public partial class Program;
