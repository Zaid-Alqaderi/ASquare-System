using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Careers.Infrastructure;
using A.Square.InternalSystem.Chat.Api;
using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Infrastructure;
using A.Square.InternalSystem.Host;
using A.Square.InternalSystem.Host.Configuration;
using A.Square.InternalSystem.Identity.Api;
using A.Square.InternalSystem.Identity.Infrastructure;
using A.Square.InternalSystem.Organization.Infrastructure;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Website.Cms.Infrastructure;
using A.Square.InternalSystem.Website.Content.Infrastructure;
using A.Square.InternalSystem.Website.Submissions.Infrastructure;
using global::A.Square.InternalSystem.Email;
using global::A.Square.InternalSystem.FileStorage;
using global::A.Square.InternalSystem.Turnstile;

LocalDotEnv.ApplyRepoFile();
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpContextAccessor();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<IExternalRequestIdentityAccessor, TemporaryHumanJwtExternalRequestIdentityAccessor>();
builder.Services.AddInternalPersistence(builder.Configuration);
builder.Services.AddEmailInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddFileStorageInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddTurnstileInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddOrganizationInfrastructure();
builder.Services.AddIdentityInfrastructure();
builder.Services.AddWebsiteContentInfrastructure();
builder.Services.AddWebsiteCmsInfrastructure();
builder.Services.AddCareersInfrastructure();
builder.Services.AddWebsiteSubmissionsInfrastructure(builder.Configuration);
builder.Services.AddInternalChatInfrastructure(builder.Configuration, builder.Environment);
builder.Services.AddChatRateLimiting(builder.Configuration);
builder.Services.AddScoped<IChatActorResolver, ChatActorResolver>();
builder.Services.AddScoped<ICurrentEmployeeAccessor, HttpCurrentEmployeeAccessor>();
builder.Services.AddHumanAccessAuthentication();
builder.Services.AddChatUseAuthorization();
builder.Services.AddInternalFrontendCors(builder.Configuration, builder.Environment);
builder.Services.AddHostApiControllers();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    await DevelopmentSeeding.SeedAsync(app);
}

app.UseExceptionHandler();
app.UseCors();
app.UseChatHubBearerRedaction();
app.UseAuthentication();
app.UseWorkerAuthentication();
app.UseChatEmployeeIdentity();
app.UseRateLimiter();
app.UseAuthorization();
app.UseChatOperationalLimits();
app.MapApplicationHealthChecks();
app.MapControllers();
app.MapHub<ChatHub>("/hubs/chat").RequireAuthorization(ChatAuthorization.Use);

await app.RunAsync();

public partial class Program;
