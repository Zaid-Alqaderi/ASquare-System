using A.Square.InternalSystem.Website.Submissions.Application.CareerApplications.AcceptCareerApplication;
using A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.AcceptMeetingBooking;
using A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.GetMeetingAvailability;
using A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.GetMeetingAvailableDates;
using A.Square.InternalSystem.Website.Submissions.Application.Ports;
using A.Square.InternalSystem.Website.Submissions.Application.Review;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceManagement;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceRequests.AcceptServiceRequest;
using A.Square.InternalSystem.Website.Submissions.Application.Settings.GetSubmissionSettings;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.CareerApplications;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Configuration;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.MeetingBookings;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Queries;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Review;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.ServiceManagement;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.ServiceManagement.Seeding;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.ServiceRequests;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Settings;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Workers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure;

public static class WebsiteSubmissionsInfrastructureExtensions
{
    public static IServiceCollection AddWebsiteSubmissionsInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<SubmissionsWorkerOptions>()
            .Bind(configuration.GetSection(SubmissionsWorkerOptions.SectionName));

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<SubmissionReferenceCodeGenerator>();
        services.AddScoped<IWebsiteIntakeGate, WebsiteIntakeGate>();
        services.AddScoped<ISubmissionSettingsQueries, SubmissionSettingsQueries>();
        services.AddScoped<IGetMeetingAvailability, GetMeetingAvailabilityHandler>();
        services.AddScoped<IGetMeetingAvailableDates, GetMeetingAvailableDatesHandler>();
        services.AddScoped<IGetSubmissionSettings, GetSubmissionSettingsHandler>();
        services.AddScoped<IAcceptMeetingBooking, AcceptMeetingBookingHandler>();
        services.AddScoped<IAcceptServiceRequest, AcceptServiceRequestHandler>();
        services.AddScoped<IAcceptCareerApplication, AcceptCareerApplicationHandler>();
        services.AddScoped<IServiceManagementCommands, ServiceManagementCommandHandler>();
        services.AddScoped<IServiceManagementQueries, ServiceManagementQueryHandler>();
        services.AddScoped<ISubmissionReviewQueries, SubmissionReviewQueryHandler>();
        services.AddScoped<ISubmissionReviewCommands, SubmissionReviewCommandHandler>();
        services.AddScoped<ServicesDevelopmentSeeder>();
        services.AddHostedService<NotificationOutboxBackgroundService>();
        services.AddHostedService<AttachmentScanBackgroundService>();
        return services;
    }
}
