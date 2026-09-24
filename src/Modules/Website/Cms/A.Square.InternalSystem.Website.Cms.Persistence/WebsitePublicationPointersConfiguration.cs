using A.Square.InternalSystem.Services.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Content.Persistence;

/// <summary>
/// Configures published-event FKs on CMS/service roots (formerly ContentGovernance contributor).
/// </summary>
public static class WebsiteContentPublicationPointersConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CompanyProfile>()
            .HasOne<CompanyProfilePublicationEvent>()
            .WithMany()
            .HasForeignKey(profile => new { profile.Id, profile.PublishedRevisionId, profile.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.CompanyProfileId, evt.CompanyProfileRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_company_profile_published_event");

        modelBuilder.Entity<DepartmentPageContent>()
            .HasOne<DepartmentPublicationEvent>()
            .WithMany()
            .HasForeignKey(department => new { department.Id, department.PublishedRevisionId, department.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.DepartmentId, evt.DepartmentRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_website_departments_published_event");

        modelBuilder.Entity<Service>()
            .HasOne<ServicePublicationEvent>()
            .WithMany()
            .HasForeignKey(service => new { service.Id, service.PublishedRevisionId, service.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.ServiceId, evt.ServiceRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_services_published_event");

        modelBuilder.Entity<ContactChannel>()
            .HasOne<ContactChannelPublicationEvent>()
            .WithMany()
            .HasForeignKey(channel => new { channel.Id, channel.PublishedRevisionId, channel.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.ContactChannelId, evt.ContactChannelRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_contact_channels_published_event");

        modelBuilder.Entity<DepartmentCatalog>()
            .HasOne<DepartmentCatalogPublicationEvent>()
            .WithMany()
            .HasForeignKey(catalog => new { catalog.Id, catalog.PublishedRevisionId, catalog.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.DepartmentCatalogId, evt.DepartmentCatalogRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_department_catalogs_published_event");

        modelBuilder.Entity<ServiceCatalog>()
            .HasOne<ServiceCatalogPublicationEvent>()
            .WithMany()
            .HasForeignKey(catalog => new { catalog.Id, catalog.PublishedRevisionId, catalog.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.ServiceCatalogId, evt.ServiceCatalogRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_service_catalogs_published_event");

        modelBuilder.Entity<ContactCatalog>()
            .HasOne<ContactCatalogPublicationEvent>()
            .WithMany()
            .HasForeignKey(catalog => new { catalog.Id, catalog.PublishedRevisionId, catalog.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.ContactCatalogId, evt.ContactCatalogRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_contact_catalogs_published_event");

        modelBuilder.Entity<HomePageContent>()
            .HasOne<HomePagePublicationEvent>()
            .WithMany()
            .HasForeignKey(content => new { content.Id, content.PublishedRevisionId, content.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.HomePageContentId, evt.HomePageContentRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_home_page_content_published_event");

        modelBuilder.Entity<ContactPageContent>()
            .HasOne<ContactPagePublicationEvent>()
            .WithMany()
            .HasForeignKey(content => new { content.Id, content.PublishedRevisionId, content.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.ContactPageContentId, evt.ContactPageContentRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_contact_page_content_published_event");
    }
}
