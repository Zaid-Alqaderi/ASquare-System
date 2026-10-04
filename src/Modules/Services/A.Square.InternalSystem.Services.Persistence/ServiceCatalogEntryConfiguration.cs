using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Services.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Services.Persistence;

public sealed class ServiceCatalogEntryConfiguration : IEntityTypeConfiguration<ServiceCatalogEntry>
{
    public void Configure(EntityTypeBuilder<ServiceCatalogEntry> builder)
    {
        builder.ToTable("service_catalog_entries", "internal");

        builder.HasKey(entry => entry.Id);

        builder.Property(entry => entry.Id)
            .HasColumnName("id");

        builder.Property(entry => entry.ServiceCatalogRevisionId)
            .HasColumnName("service_catalog_revision_id")
            .IsRequired();

        builder.Property(entry => entry.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        builder.Property(entry => entry.ServiceId)
            .HasColumnName("service_id")
            .IsRequired();

        builder.Property(entry => entry.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.HasOne<ServiceCatalogRevision>()
            .WithMany()
            .HasForeignKey(entry => new { entry.ServiceCatalogRevisionId, entry.DepartmentId })
            .HasPrincipalKey(revision => new { revision.Id, revision.DepartmentId })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired()
            .HasConstraintName("fk_service_catalog_entries_revision_department");

        builder.HasOne<Service>()
            .WithMany()
            .HasForeignKey(entry => new { entry.ServiceId, entry.DepartmentId })
            .HasPrincipalKey(service => new { service.Id, service.DepartmentId })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired()
            .HasConstraintName("fk_service_catalog_entries_service_department");

        builder.HasIndex(entry => new { entry.ServiceCatalogRevisionId, entry.DisplayOrder })
            .IsUnique()
            .HasDatabaseName("ux_service_catalog_entries_revision_display_order");

        builder.HasIndex(entry => new { entry.ServiceCatalogRevisionId, entry.ServiceId })
            .IsUnique()
            .HasDatabaseName("ux_service_catalog_entries_revision_service");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_service_catalog_entries_display_order",
                WebsiteContentSchemaConstraints.DisplayOrderBounds));
    }
}
