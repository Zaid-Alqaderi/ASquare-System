using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Services.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Services.Persistence;

public sealed class ServiceCatalogConfiguration : IEntityTypeConfiguration<ServiceCatalog>
{
    public void Configure(EntityTypeBuilder<ServiceCatalog> builder)
    {
        builder.ToTable("service_catalogs", "internal");

        builder.HasKey(catalog => catalog.Id);

        builder.Property(catalog => catalog.Id)
            .HasColumnName("id");

        builder.Property(catalog => catalog.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        builder.Property(catalog => catalog.ActiveDraftRevisionId)
            .HasColumnName("active_draft_revision_id")
            .IsRequired(false);

        builder.Property(catalog => catalog.PublishedRevisionId)
            .HasColumnName("published_revision_id")
            .IsRequired(false);

        builder.Property(catalog => catalog.PublishedEventId)
            .HasColumnName("published_event_id")
            .IsRequired(false);

        builder.Property(catalog => catalog.IsArchived)
            .HasColumnName("is_archived")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(catalog => catalog.RowVersion)
            .HasColumnName("row_version")
            .HasDefaultValue(0L)
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(catalog => catalog.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(catalog => catalog.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.HasOne<Department>()
            .WithMany()
            .HasForeignKey(catalog => catalog.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasAlternateKey(catalog => new { catalog.Id, catalog.DepartmentId })
            .HasName("ak_service_catalogs_id_department_id");

        builder.HasIndex(catalog => catalog.DepartmentId)
            .IsUnique()
            .HasDatabaseName("ux_service_catalogs_department_id");

        builder.HasOne(catalog => catalog.ActiveDraftRevision)
            .WithMany()
            .HasForeignKey(catalog => new { catalog.Id, catalog.ActiveDraftRevisionId })
            .HasPrincipalKey(revision => new { revision.ServiceCatalogId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_service_catalogs_active_draft_revision");

        builder.HasOne(catalog => catalog.PublishedRevision)
            .WithMany()
            .HasForeignKey(catalog => new { catalog.Id, catalog.PublishedRevisionId })
            .HasPrincipalKey(revision => new { revision.ServiceCatalogId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_service_catalogs_published_revision");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_service_catalogs_published_pointers_paired",
                WebsiteContentSchemaConstraints.PublishedPointersPaired));
    }
}
