using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class DepartmentCatalogEntryConfiguration : IEntityTypeConfiguration<DepartmentCatalogEntry>
{
    public void Configure(EntityTypeBuilder<DepartmentCatalogEntry> builder)
    {
        builder.ToTable("department_catalog_entries", "internal");

        builder.HasKey(entry => entry.Id);

        builder.Property(entry => entry.Id)
            .HasColumnName("id");

        builder.Property(entry => entry.DepartmentCatalogRevisionId)
            .HasColumnName("department_catalog_revision_id")
            .IsRequired();

        builder.Property(entry => entry.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        builder.Property(entry => entry.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.HasOne<DepartmentCatalogRevision>()
            .WithMany()
            .HasForeignKey(entry => entry.DepartmentCatalogRevisionId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasOne<DepartmentPageContent>()
            .WithMany()
            .HasForeignKey(entry => entry.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(entry => new { entry.DepartmentCatalogRevisionId, entry.DisplayOrder })
            .IsUnique()
            .HasDatabaseName("ux_department_catalog_entries_revision_display_order");

        builder.HasIndex(entry => new { entry.DepartmentCatalogRevisionId, entry.DepartmentId })
            .IsUnique()
            .HasDatabaseName("ux_department_catalog_entries_revision_department");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_department_catalog_entries_display_order",
                WebsiteContentSchemaConstraints.DisplayOrderBounds));
    }
}
