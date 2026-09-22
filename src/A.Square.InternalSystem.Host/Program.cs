using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Api;
using A.Square.InternalSystem.EmploymentPortal.Api;
using A.Square.InternalSystem.FilesRepository.Api;
using A.Square.InternalSystem.FileStorage.Infrastructure;
using A.Square.InternalSystem.Host;
using A.Square.InternalSystem.Host.DevelopmentIdentity;
using A.Square.InternalSystem.MeetingDetails.Api;
using A.Square.InternalSystem.Organization.Api;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Profiles.Api;
using A.Square.InternalSystem.TaskManagement.Api;
using A.Square.InternalSystem.VendorDirectory.Api;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<IExternalRequestIdentityAccessor, UnauthenticatedExternalRequestIdentityAccessor>();
builder.Services.AddInternalPersistence(builder.Configuration);
builder.Services.AddDevelopmentRequestIdentity(builder.Environment, builder.Configuration);
builder.Services.AddOrganizationModule();
builder.Services.AddProfilesModule();
builder.Services.AddCalendarModule();
builder.Services.AddMeetingDetailsModule();
builder.Services.AddVendorDirectoryModule();
builder.Services.AddTaskManagementModule();
builder.Services.AddFileStorageInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddFilesRepositoryModule();
builder.Services.AddEmploymentPortalModule();

var app = builder.Build();

app.UseExceptionHandler();
app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false,
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(InternalPersistenceExtensions.ReadyHealthCheckTag),
});
app.MapProfilesEndpoints();
app.MapCalendarEndpoints();
app.MapMeetingDetailsEndpoints();
app.MapVendorDirectoryEndpoints();
app.MapTaskManagementEndpoints();
app.MapFilesRepositoryEndpoints();
app.MapEmploymentPortalEndpoints();

app.Run();

public partial class Program;
