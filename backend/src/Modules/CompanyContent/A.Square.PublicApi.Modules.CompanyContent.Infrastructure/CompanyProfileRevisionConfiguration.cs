using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.PublicApi.Modules.CompanyContent.Infrastructure;

internal sealed class CompanyProfileRevisionConfiguration : IEntityTypeConfiguration<CompanyProfileRevision>
{
    public void Configure(EntityTypeBuilder<CompanyProfileRevision> builder)
    {
        builder.ToTable("company_profile_revisions");

        builder.HasKey(revision => revision.Id);

        builder.Property(revision => revision.Id)
            .HasColumnName("id");

        builder.Property(revision => revision.CompanyProfileId)
            .HasColumnName("company_profile_id")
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

        builder.Property(revision => revision.Tagline)
            .HasColumnName("tagline")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(revision => revision.Definition)
            .HasColumnName("definition")
            .HasMaxLength(8000)
            .IsRequired();

        builder.Property(revision => revision.Story)
            .HasColumnName("story")
            .HasMaxLength(16000)
            .IsRequired();

        builder.Property(revision => revision.Vision)
            .HasColumnName("vision")
            .HasMaxLength(8000)
            .IsRequired(false);

        builder.Property(revision => revision.HomeHeroHeadline)
            .HasColumnName("home_hero_headline")
            .HasMaxLength(500)
            .IsRequired(false);

        builder.Property(revision => revision.HomeHeroBody)
            .HasColumnName("home_hero_body")
            .HasMaxLength(4000)
            .IsRequired(false);

        builder.Property(revision => revision.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(revision => revision.CreatedByTenantId)
            .HasColumnName("created_by_tenant_id")
            .IsRequired(false);

        builder.Property(revision => revision.CreatedByObjectId)
            .HasColumnName("created_by_object_id")
            .IsRequired(false);

        builder.HasOne<CompanyProfile>()
            .WithMany()
            .HasForeignKey(revision => revision.CompanyProfileId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasAlternateKey(revision => new { revision.CompanyProfileId, revision.Id })
            .HasName("ak_company_profile_revisions_company_profile_id_id");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_company_profile_revisions_schema_version",
                ContentSchemaConstraints.SchemaVersionAtLeastOne));
    }
}
