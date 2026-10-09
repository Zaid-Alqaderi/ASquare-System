using A.Square.InternalSystem.Website.Submissions.Api;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Api;
using A.Square.InternalSystem.Careers.Infrastructure;
using A.Square.InternalSystem.Chat.Api;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Infrastructure;
using A.Square.InternalSystem.EmploymentPortal.Api;
using A.Square.InternalSystem.FilesRepository.Api;
using A.Square.InternalSystem.FileStorage.Infrastructure;
using A.Square.InternalSystem.Host;
using A.Square.InternalSystem.Host.Configuration;
using A.Square.InternalSystem.Identity.Api;
using A.Square.InternalSystem.Identity.Infrastructure;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Identity.Infrastructure.Security;
using A.Square.InternalSystem.Leave.Api;
using A.Square.InternalSystem.MeetingDetails.Api;
using A.Square.InternalSystem.Notes.Api;
using A.Square.InternalSystem.Organization.Infrastructure;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Profiles.Api;
using A.Square.InternalSystem.Projects.Api;
using A.Square.InternalSystem.Reports.Api;
using A.Square.InternalSystem.TaskManagement.Api;
using A.Square.InternalSystem.VendorDirectory.Api;
using A.Square.InternalSystem.Website.Cms.Api;
using A.Square.InternalSystem.Website.Cms.Infrastructure;
using A.Square.InternalSystem.Website.Content.Infrastructure;
using A.Square.InternalSystem.Website.Submissions.Infrastructure;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;
using Microsoft.Extensions.Options;
using global::A.Square.InternalSystem.Email;
using global::A.Square.InternalSystem.Turnstile;

LocalDotEnv.ApplyRepoFile(args);
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpContextAccessor();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddSingleton<IExternalRequestIdentityAccessor, HumanAccessExternalRequestIdentityAccessor>();
builder.Services.AddInternalPersistence(builder.Configuration);
builder.Services.AddEmailInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddFileStorageInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddTurnstileInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddOrganizationInfrastructure();
builder.Services.AddScoped<ICurrentEmployeeAccessor, HttpCurrentEmployeeAccessor>();
builder.Services.AddIdentityInfrastructure();
// D-038: outside Development the container filesystem does not survive a redeploy, so the Data Protection key
// ring moves from FileSystemXmlRepository (Identity.Infrastructure's default) to Postgres via the existing
// InternalSystemDbContext, protected at rest with a certificate. This lives here, not in Identity.Infrastructure,
// because only the Host and Bootstrap.Cli may reference A.Square.InternalSystem.Persistence directly
// (enforced by Only_host_references_the_central_writable_persistence_project). PostConfigureOptions always
// runs after every IConfigureOptions, so this reliably overrides Identity.Infrastructure's registration
// regardless of call order.
builder.Services.AddSingleton<IPostConfigureOptions<KeyManagementOptions>>(provider =>
    new PostConfigureOptions<KeyManagementOptions>(Options.DefaultName, options =>
    {
        if (builder.Environment.IsDevelopment())
        {
            return;
        }

        var loggerFactory = provider.GetRequiredService<ILoggerFactory>();
        options.XmlRepository = new EntityFrameworkCoreXmlRepository<InternalSystemDbContext>(provider, loggerFactory);

        var certificate = DataProtectionCertificate.Resolve(builder.Configuration)
            ?? throw new InvalidOperationException(
                $"{DataProtectionCertificate.PathConfigurationKey} is required outside Development: Data " +
                "Protection keys are stored in Postgres (D-038) and must be protected at rest with a " +
                "certificate, not persisted as plaintext XML. See docs/security/data-protection-key-revocation.md.");
        options.XmlEncryptor = new CertificateXmlEncryptor(certificate, loggerFactory);
    }));
builder.Services.Configure<CeoBootstrapOptions>(builder.Configuration.GetSection(CeoBootstrapOptions.SectionName));
builder.Services.AddWebsiteContentInfrastructure();
builder.Services.AddWebsiteCmsInfrastructure();
builder.Services.AddScoped<CmsContentAuthorizationFilter>();
builder.Services.AddScoped<WebsiteSettingsAuthorizationFilter>();
builder.Services.AddScoped<WebsitePanelAuthorizationFilter>();
builder.Services.AddScoped<CmsAccessAuthorizationFilter>();
builder.Services.AddCareersInfrastructure();
builder.Services.AddWebsiteSubmissionsInfrastructure(builder.Configuration);
builder.Services.AddInternalChatInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddChatRateLimiting(builder.Configuration);
builder.Services.AddSubmissionRateLimiting(builder.Configuration);
builder.Services.AddCmsAccessRateLimiting(builder.Configuration);
builder.Services.Configure<A.Square.InternalSystem.Identity.Infrastructure.CmsAccess.CmsAccessOptions>(
    builder.Configuration.GetSection(A.Square.InternalSystem.Identity.Infrastructure.CmsAccess.CmsAccessOptions.SectionName));
builder.Services.AddScoped<IChatActorResolver, ChatActorResolver>();
builder.Services.AddHumanAccessAuthentication();
builder.Services.AddChatUseAuthorization();
builder.Services.AddInternalAuthorization();
builder.Services.AddInternalEdge();
builder.Services.AddInternalFrontendCors(builder.Configuration, builder.Environment);
builder.Services.AddHostApiControllers();
builder.Services.AddProfilesModule();
builder.Services.AddCalendarModule();
builder.Services.AddMeetingDetailsModule();
builder.Services.AddVendorDirectoryModule();
builder.Services.AddTaskManagementModule();
builder.Services.AddFilesRepositoryModule();
builder.Services.AddProjectsModule();
builder.Services.AddEmploymentPortalModule();
builder.Services.AddReportsModule();
builder.Services.AddNotesModule();
builder.Services.AddLeaveModule();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await DevelopmentSeeding.SeedAsync(app);
}

// Every environment: provisions the CEO from secrets, and only when Identity:CeoBootstrap:Enabled is set.
await using (var ceoScope = app.Services.CreateAsyncScope())
{
    await ceoScope.ServiceProvider.GetRequiredService<ICeoBootstrap>().RunAsync();
}

// Edge pipeline order matters: forwarded headers first (client IP + scheme for everything below),
// then HSTS, CORS, the CSRF header check, and only then authentication.
app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseExceptionHandler();
app.UseRouting();
app.UseCors();
app.UseCsrfProtection();
app.UseChatHubBearerRedaction();
app.UseAuthentication();
app.UseWorkerAuthentication();
app.UseChatEmployeeIdentity();
app.UseRateLimiter();
app.UseAuthorization();
app.UseChatOperationalLimits();
app.MapApplicationHealthChecks();
app.MapControllers();
if (!app.Environment.IsProduction())
{
    app.MapOpenApi().RequireAuthorization(InternalAuthorizationPolicies.AuthenticatedInternalUser);
}
app.MapHub<ChatHub>("/hubs/chat").RequireAuthorization(ChatAuthorization.Use);
app.MapProfilesEndpoints();
app.MapCalendarEndpoints();
app.MapMeetingDetailsEndpoints();
app.MapVendorDirectoryEndpoints();
app.MapTaskManagementEndpoints();
app.MapFilesRepositoryEndpoints();
app.MapProjectsEndpoints();
app.MapEmploymentPortalEndpoints();
app.MapReportsEndpoints();
app.MapNotesEndpoints();
app.MapLeaveEndpoints();

await app.RunAsync();

public partial class Program;
