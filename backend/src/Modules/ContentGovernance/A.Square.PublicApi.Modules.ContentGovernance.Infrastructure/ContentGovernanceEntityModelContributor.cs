using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Modules.ContentGovernance.Domain;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.Modules.ContentGovernance.Infrastructure;

internal sealed class ContentGovernanceEntityModelContributor : IEntityModelContributor
{
    public void ApplyConfigurations(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(ContentGovernanceEntityModelContributor).Assembly);

        modelBuilder.Entity<CompanyProfile>()
            .HasOne<CompanyProfilePublicationEvent>()
            .WithMany()
            .HasForeignKey(root => new { root.Id, root.PublishedRevisionId, root.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.CompanyProfileId, evt.CompanyProfileRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_company_profile_published_event");

        modelBuilder.Entity<Department>()
            .HasOne<DepartmentPublicationEvent>()
            .WithMany()
            .HasForeignKey(root => new { root.Id, root.PublishedRevisionId, root.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.DepartmentId, evt.DepartmentRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_departments_published_event");

        modelBuilder.Entity<Service>()
            .HasOne<ServicePublicationEvent>()
            .WithMany()
            .HasForeignKey(root => new { root.Id, root.PublishedRevisionId, root.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.ServiceId, evt.ServiceRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_services_published_event");

        modelBuilder.Entity<ContactChannel>()
            .HasOne<ContactChannelPublicationEvent>()
            .WithMany()
            .HasForeignKey(root => new { root.Id, root.PublishedRevisionId, root.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.ContactChannelId, evt.ContactChannelRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_contact_channels_published_event");

        modelBuilder.Entity<DepartmentCatalog>()
            .HasOne<DepartmentCatalogPublicationEvent>()
            .WithMany()
            .HasForeignKey(root => new { root.Id, root.PublishedRevisionId, root.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.DepartmentCatalogId, evt.DepartmentCatalogRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_department_catalogs_published_event");

        modelBuilder.Entity<ServiceCatalog>()
            .HasOne<ServiceCatalogPublicationEvent>()
            .WithMany()
            .HasForeignKey(root => new { root.Id, root.PublishedRevisionId, root.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.ServiceCatalogId, evt.ServiceCatalogRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_service_catalogs_published_event");

        modelBuilder.Entity<ContactCatalog>()
            .HasOne<ContactCatalogPublicationEvent>()
            .WithMany()
            .HasForeignKey(root => new { root.Id, root.PublishedRevisionId, root.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.ContactCatalogId, evt.ContactCatalogRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_contact_catalogs_published_event");
    }
}
