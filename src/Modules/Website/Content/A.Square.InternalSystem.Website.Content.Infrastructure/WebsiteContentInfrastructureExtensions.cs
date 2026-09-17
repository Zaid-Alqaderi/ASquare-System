using A.Square.InternalSystem.Website.Content.Application.Contact.GetContactPage;
using A.Square.InternalSystem.Website.Content.Application.Departments.GetDepartmentBySlug;
using A.Square.InternalSystem.Website.Content.Application.Departments.ListDepartments;
using A.Square.InternalSystem.Website.Content.Application.Home.GetHomeContent;
using A.Square.InternalSystem.Website.Content.Application.Legal.GetLegalDocument;
using A.Square.InternalSystem.Website.Content.Application.Ports;
using A.Square.InternalSystem.Website.Content.Application.Site.GetSiteProfile;
using A.Square.InternalSystem.Website.Content.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Website.Content.Infrastructure.Queries;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Website.Content.Infrastructure;

public static class WebsiteContentInfrastructureExtensions
{
    public static IServiceCollection AddWebsiteContentInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<IPublishedWebsiteContentQueries, PublishedWebsiteContentQueries>();
        services.AddScoped<IGetSiteProfile, GetSiteProfileHandler>();
        services.AddScoped<IGetHomeContent, GetHomeContentHandler>();
        services.AddScoped<IGetLegalDocument, GetLegalDocumentHandler>();
        services.AddScoped<IListDepartments, ListDepartmentsHandler>();
        services.AddScoped<IGetDepartmentBySlug, GetDepartmentBySlugHandler>();
        services.AddScoped<IGetContactPage, GetContactPageHandler>();
        services.AddScoped<WebsitePublishedContentDevelopmentSeeder>();
        return services;
    }
}
