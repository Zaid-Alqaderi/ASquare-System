using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Careers.Application;
using A.Square.InternalSystem.Employment.Application;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.Leave.Application;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.Notes.Application;
using A.Square.InternalSystem.Organization.Application;
using A.Square.InternalSystem.Organization.Infrastructure.Committees;
using A.Square.InternalSystem.Organization.Infrastructure.EmploymentPortal;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.Projects.Application;
using A.Square.InternalSystem.Reports.Application;
using A.Square.InternalSystem.TaskManagement.Application;
using A.Square.InternalSystem.VendorDirectory.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using A.Square.InternalSystem.Website.Submissions.Application.Ports;

namespace A.Square.InternalSystem.Persistence;

public static class InternalPersistenceExtensions
{
    public const string ReadyHealthCheckTag = "ready";

    public static IServiceCollection AddInternalPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<InternalDatabaseOptions>()
            .Configure(options => options.ConnectionString = configuration.GetConnectionString("InternalDatabase"))
            .Validate(options => !string.IsNullOrWhiteSpace(options.ConnectionString),
                "ConnectionStrings:InternalDatabase must be supplied through configuration or environment variables.")
            .ValidateOnStart();

        services.AddDbContext<InternalSystemDbContext>((serviceProvider, options) =>
        {
            var connectionString = serviceProvider.GetRequiredService<IOptions<InternalDatabaseOptions>>().Value.ConnectionString!;
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "internal");
            });
            options.AddInterceptors(new MeetingDetailsForUpdateCommandInterceptor());
        });
        services.AddScoped<IInternalSystemDbSession>(serviceProvider =>
            serviceProvider.GetRequiredService<InternalSystemDbContext>());
        foreach (var contributor in InternalModelConfigurationCatalog.CreateApprovedContributors())
        {
            services.AddSingleton<IInternalModelConfigurationContributor>(contributor);
        }

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<ICurrentEmployeeContextResolver, DatabaseCurrentEmployeeContextResolver>();
        services.AddScoped<IEmployeeIdentityLinkRequestService, DatabaseEmployeeIdentityLinkRequestService>();
        services.AddScoped<IEmployeeIdentityLinkQueryService, DatabaseEmployeeIdentityLinkQueryService>();
        services.AddScoped<IEmployeeCredentialQueryService, DatabaseEmployeeCredentialQueryService>();
        services.AddScoped<IIdentityAuditWriter, DatabaseIdentityAuditWriter>();
        services.AddScoped<IIdentityAuditHistoryReader, DatabaseIdentityAuditHistoryReader>();
        services.AddScoped<INotificationOutboxWriter, EfNotificationOutboxWriter>();
        services.AddScoped<ISharedAuditEventWriter, SharedAuditEventWriter>();
        services.AddScoped<ISubmissionAuditWriter, DatabaseSubmissionAuditWriter>();
        services.AddScoped<IEmployeeProfileProvisioningService, DatabaseEmployeeProfileProvisioningService>();
        services.AddScoped<IProfileDirectoryService, DatabaseProfileDirectoryService>();
        services.AddScoped<IProfileUpdateService, DatabaseProfileUpdateService>();
        services.AddScoped<IProfileActivityService, DatabaseProfileActivityService>();
        services.AddScoped<ICalendarQueryService, DatabaseCalendarQueryService>();
        services.AddScoped<ICalendarCommandService, DatabaseCalendarCommandService>();
        services.AddScoped<ICalendarMeetingDetailsParentAccess, DatabaseCalendarMeetingDetailsParentAccess>();
        services.AddScoped<ICalendarBusyTimeReader, DatabaseCalendarBusyTimeReader>();
        services.AddScoped<ICareerOpportunityManagementService, DatabaseCareerOpportunityManagementService>();
        services.AddScoped<IMeetingDetailsQueryService, DatabaseMeetingDetailsQueryService>();
        services.AddScoped<IMeetingDetailsCommandService, DatabaseMeetingDetailsCommandService>();
        services.AddScoped<IVendorDirectoryQueryService, DatabaseVendorDirectoryQueryService>();
        services.AddScoped<IVendorDirectoryCommandService, DatabaseVendorDirectoryCommandService>();
        services.AddScoped<ITaskManagementQueryService, DatabaseTaskManagementQueryService>();
        services.AddScoped<ITaskManagementCommandService, DatabaseTaskManagementCommandService>();
        services.AddScoped<IStoredFileObjectService, DatabaseStoredFileObjectService>();
        services.AddScoped<IFilesRepositoryQueryService, DatabaseFilesRepositoryQueryService>();
        services.AddScoped<IFilesRepositoryCommandService, DatabaseFilesRepositoryCommandService>();
        services.AddScoped<IFilesRepositoryExternalLinkQueryService, DatabaseFilesRepositoryExternalLinkQueryService>();
        services.AddScoped<IFilesRepositoryExternalLinkCommandService, DatabaseFilesRepositoryExternalLinkCommandService>();
        services.AddScoped<IProjectsQueryService, DatabaseProjectsQueryService>();
        services.AddScoped<IProjectsCommandService, DatabaseProjectsCommandService>();
        services.AddScoped<IReportsQueryService, DatabaseReportsQueryService>();
        services.AddScoped<IReportsCommandService, DatabaseReportsCommandService>();
        services.AddScoped<INotesService, DatabaseNotesService>();
        services.AddScoped<IOrganizationalGroupMembershipCommandService, DatabaseOrganizationalGroupMembershipCommandService>();
        services.AddScoped<IOrganizationalGroupQueryService, OrganizationalGroupQueryService>();
        services.AddScoped<IOrganizationalGroupCommandService, OrganizationalGroupCommandService>();
        services.AddScoped<IEmploymentPortalQueryService, DatabaseEmploymentPortalQueryService>();
        services.AddScoped<IEmploymentPortalCommandService, OrganizationEmploymentCommandService>();
        services.AddScoped<ICompanyWorkforceBootstrapService, DatabaseCompanyWorkforceBootstrapService>();
        services.AddScoped<ICompanyIdentityLinkBootstrapService, DatabaseCompanyIdentityLinkBootstrapService>();
        services.AddScoped<IDevelopmentSampleDataService, DatabaseDevelopmentSampleDataService>();
        services.AddScoped<ILeaveQueryService, DatabaseLeaveQueryService>();
        services.AddScoped<ILeaveCommandService, DatabaseLeaveCommandService>();
        services.AddScoped<ILeaveAvailabilityQueryService, DatabaseLeaveAvailabilityQueryService>();
        services.AddHealthChecks()
            .AddDbContextCheck<InternalSystemDbContext>(
                "internal_database",
                tags: [ReadyHealthCheckTag]);

        return services;
    }

    private sealed class InternalDatabaseOptions
    {
        public string? ConnectionString { get; set; }
    }
}
