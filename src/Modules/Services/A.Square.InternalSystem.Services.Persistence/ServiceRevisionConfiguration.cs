using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Services.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Services.Persistence;

public sealed class ServiceRevisionConfiguration : IEntityTypeConfiguration<ServiceRevision>
{
    public void Configure(EntityTypeBuilder<ServiceRevision> builder)
    {
        builder.ToTable("service_revisions", "internal");

        builder.HasKey(revision => revision.Id);

        builder.Property(revision => revision.Id)
            .HasColumnName("id");

        builder.Property(revision => revision.ServiceId)
            .HasColumnName("service_id")
            .IsRequired();

        builder.Property(revision => revision.SchemaVersion)
            .HasColumnName("schema_version")
            .IsRequired();

        builder.Property(revision => revision.ContentChecksum)
            .HasColumnName("content_checksum")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(revision => revision.Title)
            .HasColumnName("title")
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(revision => revision.Description)
            .HasColumnName("description")
            .HasMaxLength(8000)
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

        builder.HasOne<Service>()
            .WithMany()
            .HasForeignKey(revision => revision.ServiceId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasAlternateKey(revision => new { revision.ServiceId, revision.Id })
            .HasName("ak_service_revisions_service_id_id");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_service_revisions_schema_version",
                WebsiteContentSchemaConstraints.SchemaVersionAtLeastOne);
            table.HasCheckConstraint(
                "ck_service_revisions_title_nonempty",
                "length(btrim(title)) > 0");
        });
    }
}
