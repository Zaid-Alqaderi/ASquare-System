using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class DepartmentRevisionConfiguration : IEntityTypeConfiguration<DepartmentRevision>
{
    public void Configure(EntityTypeBuilder<DepartmentRevision> builder)
    {
        builder.ToTable("department_revisions", "internal");

        builder.HasKey(revision => revision.Id);

        builder.Property(revision => revision.Id)
            .HasColumnName("id");

        builder.Property(revision => revision.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        builder.Property(revision => revision.SchemaVersion)
            .HasColumnName("schema_version")
            .IsRequired();

        builder.Property(revision => revision.ContentChecksum)
            .HasColumnName("content_checksum")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(revision => revision.Name)
            .HasColumnName("name")
            .HasMaxLength(160)
            .IsRequired();

        builder.Property(revision => revision.Summary)
            .HasColumnName("summary")
            .HasMaxLength(2000)
            .IsRequired();

        builder.Property(revision => revision.Description)
            .HasColumnName("description")
            .HasMaxLength(16000)
            .IsRequired();

        builder.Property(revision => revision.Tagline)
            .HasColumnName("tagline")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(revision => revision.ShortDescription)
            .HasColumnName("short_description")
            .HasMaxLength(4000)
            .IsRequired(false);

        builder.Property(revision => revision.ListingTitle)
            .HasColumnName("listing_title")
            .HasMaxLength(500)
            .IsRequired(false);

        builder.Property(revision => revision.ListingBody)
            .HasColumnName("listing_body")
            .HasMaxLength(8000)
            .IsRequired(false);

        builder.Property(revision => revision.LeadershipParagraph)
            .HasColumnName("leadership_paragraph")
            .HasMaxLength(4000)
            .IsRequired();

        builder.Property(revision => revision.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(revision => revision.CreatedByTenantId)
            .HasColumnName("created_by_tenant_id")
            .IsRequired(false);

        builder.Property(revision => revision.CreatedByObjectId)
            .HasColumnName("created_by_object_id")
            .IsRequired(false);

        builder.HasOne<DepartmentPageContent>()
            .WithMany()
            .HasForeignKey(revision => revision.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasAlternateKey(revision => new { revision.DepartmentId, revision.Id })
            .HasName("ak_department_revisions_department_id_id");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_department_revisions_schema_version",
                WebsiteContentSchemaConstraints.SchemaVersionAtLeastOne));
    }
}
