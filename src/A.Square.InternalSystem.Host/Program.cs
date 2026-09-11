using A.Square.InternalSystem.Application.Abstractions;
using global::A.Square.InternalSystem.Email;
using A.Square.InternalSystem.Host;
using A.Square.InternalSystem.Host.Configuration;
using A.Square.InternalSystem.Identity.Api;
using A.Square.InternalSystem.Identity.Infrastructure;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Organization.Api;
using A.Square.InternalSystem.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

LocalDotEnv.ApplyRepoFile();
var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
{
    DevelopmentWorkerEnvironment.Apply(builder.Environment.ContentRootPath);
}
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<IExternalRequestIdentityAccessor, UnauthenticatedExternalRequestIdentityAccessor>();
builder.Services.AddInternalPersistence(builder.Configuration);
builder.Services.AddEmailInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddOrganizationModule();
builder.Services.AddIdentityInfrastructure();
builder.Services.AddInternalFrontendCors(builder.Configuration, builder.Environment);
builder.Services.AddIdentityApiControllers();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    var services = scope.ServiceProvider;
    await services.GetRequiredService<IdentityEmployeeSeeder>()
        .SeedAsync();
    var workers = services.GetRequiredService<IdentityWorkerSeeder>();
    await workers.SeedAsync(
        IdentityWorkerSeeder.IdentityWorkerName,
        Environment.GetEnvironmentVariable(IdentityWorkerSeeder.SecretConfigurationKey));
    await workers.SeedAsync(
        IdentityWorkerSeeder.MfaWorkerName,
        Environment.GetEnvironmentVariable("MFA_WORKER_SECRET_KEY"));

}

app.UseExceptionHandler();
app.UseCors();
app.UseWorkerAuthentication();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(InternalPersistenceExtensions.ReadyHealthCheckTag),
});
app.MapControllers();

await app.RunAsync();

public partial class Program;
