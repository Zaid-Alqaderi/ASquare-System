using A.Square.InternalSystem.Website.Cms.Application.Company;
using A.Square.InternalSystem.Website.Cms.Application.Contact;
using A.Square.InternalSystem.Website.Cms.Application.Departments;
using A.Square.InternalSystem.Website.Cms.Application.Home;
using A.Square.InternalSystem.Website.Cms.Application.Ports;
using A.Square.InternalSystem.Website.Cms.Application.Settings;
using A.Square.InternalSystem.Website.Cms.Infrastructure.Authorization;
using A.Square.InternalSystem.Website.Cms.Infrastructure.Persistence;
using A.Square.InternalSystem.Website.Cms.Infrastructure.Persistence.Seeding;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace A.Square.InternalSystem.Website.Cms.Infrastructure;

public static class WebsiteCmsInfrastructureExtensions
{
    public static IServiceCollection AddWebsiteCmsInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<ICmsPublicationActorAccessor, CurrentEmployeeCmsPublicationActorAccessor>();
        services.AddScoped<IWebsiteCmsStore, WebsiteCmsStore>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IWebsiteSettingsAdmin, WebsiteSettingsAdmin>();
        services.AddScoped<WebsitePublishedContentDevelopmentSeeder>();
        services.AddScoped<WebsiteSettingsDevelopmentSeeder>();

        services.AddScoped<IGetOrCreateCompanyDraft, GetOrCreateCompanyDraftHandler>();
        services.AddScoped<IUpdateCompanyField, UpdateCompanyFieldHandler>();
        services.AddScoped<IUpdateCompanyValueField, UpdateCompanyValueFieldHandler>();
        services.AddScoped<IPublishCompany, PublishCompanyHandler>();

        services.AddScoped<IGetOrCreateHomeDraft, GetOrCreateHomeDraftHandler>();
        services.AddScoped<IUpdateHomeField, UpdateHomeFieldHandler>();
        services.AddScoped<IUpdateHomeBlockField, UpdateHomeBlockFieldHandler>();
        services.AddScoped<IPublishHome, PublishHomeHandler>();

        services.AddScoped<IGetOrCreateContactDraft, GetOrCreateContactDraftHandler>();
        services.AddScoped<IUpdateContactSectionField, UpdateContactSectionFieldHandler>();
        services.AddScoped<IPublishContact, PublishContactHandler>();
        services.AddScoped<IListContactChannels, ListContactChannelsHandler>();
        services.AddScoped<IGetOrCreateContactChannelDraft, GetOrCreateContactChannelDraftHandler>();
        services.AddScoped<IUpdateContactChannelField, UpdateContactChannelFieldHandler>();
        services.AddScoped<IPublishContactChannel, PublishContactChannelHandler>();

        services.AddScoped<IGetOrCreateDepartmentDraft, GetOrCreateDepartmentDraftHandler>();
        services.AddScoped<IUpdateDepartmentField, UpdateDepartmentFieldHandler>();
        services.AddScoped<IUpdateDepartmentFeatureField, UpdateDepartmentFeatureFieldHandler>();
        services.AddScoped<IPublishDepartment, PublishDepartmentHandler>();

        return services;
    }
}
