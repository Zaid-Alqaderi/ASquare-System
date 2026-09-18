using A.Square.InternalSystem.Website.Submissions.Application.CareerApplications.AcceptCareerApplication;
using A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.AcceptMeetingBooking;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceRequests.AcceptServiceRequest;
using A.Square.InternalSystem.Website.Submissions.Application.Settings.GetSubmissionSettings;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.CareerApplications;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Configuration;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.MeetingBookings;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Queries;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.ServiceRequests;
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

        services.AddOptions<SubmissionsOptions>()
            .Bind(configuration.GetSection(SubmissionsOptions.SectionName));

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<SubmissionReferenceCodeGenerator>();
        services.AddScoped<ISubmissionSettingsQueries, SubmissionSettingsQueries>();
        services.AddScoped<IGetSubmissionSettings, GetSubmissionSettingsHandler>();
        services.AddScoped<IAcceptMeetingBooking, AcceptMeetingBookingHandler>();
        services.AddScoped<IAcceptServiceRequest, AcceptServiceRequestHandler>();
        services.AddScoped<IAcceptCareerApplication, AcceptCareerApplicationHandler>();
        return services;
    }
}
