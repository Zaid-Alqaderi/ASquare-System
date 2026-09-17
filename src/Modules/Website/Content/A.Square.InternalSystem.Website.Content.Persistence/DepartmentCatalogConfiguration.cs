using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class DepartmentCatalogConfiguration : IEntityTypeConfiguration<DepartmentCatalog>
{
    public void Configure(EntityTypeBuilder<DepartmentCatalog> builder)
    {
        builder.ToTable("department_catalogs", "internal");

        builder.HasKey(catalog => catalog.Id);

        builder.Property(catalog => catalog.Id)
            .HasColumnName("id");

        builder.Property(catalog => catalog.SingletonKey)
            .HasColumnName("singleton_key")
            .HasDefaultValue((short)1)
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

        builder.HasIndex(catalog => catalog.SingletonKey)
            .IsUnique()
            .HasDatabaseName("ux_department_catalogs_singleton_key");

        builder.HasOne(catalog => catalog.ActiveDraftRevision)
            .WithMany()
            .HasForeignKey(catalog => new { catalog.Id, catalog.ActiveDraftRevisionId })
            .HasPrincipalKey(revision => new { revision.DepartmentCatalogId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_department_catalogs_active_draft_revision");

        builder.HasOne(catalog => catalog.PublishedRevision)
            .WithMany()
            .HasForeignKey(catalog => new { catalog.Id, catalog.PublishedRevisionId })
            .HasPrincipalKey(revision => new { revision.DepartmentCatalogId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_department_catalogs_published_revision");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_department_catalogs_singleton_key",
                "singleton_key = 1");
            table.HasCheckConstraint(
                "ck_department_catalogs_published_pointers_paired",
                WebsiteContentSchemaConstraints.PublishedPointersPaired);
        });
    }
}
