using A.Square.InternalSystem.Services.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Services.Persistence;

/// <summary>
/// Configures the published-event foreign keys from service roots to their publication events.
/// </summary>
public static class ServicePublicationPointersConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Service>()
            .HasOne<ServicePublicationEvent>()
            .WithMany()
            .HasForeignKey(service => new { service.Id, service.PublishedRevisionId, service.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.ServiceId, evt.ServiceRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_services_published_event");

        modelBuilder.Entity<ServiceCatalog>()
            .HasOne<ServiceCatalogPublicationEvent>()
            .WithMany()
            .HasForeignKey(catalog => new { catalog.Id, catalog.PublishedRevisionId, catalog.PublishedEventId })
            .HasPrincipalKey(evt => new { evt.ServiceCatalogId, evt.ServiceCatalogRevisionId, evt.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_service_catalogs_published_event");
    }
}
