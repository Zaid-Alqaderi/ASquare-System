using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class CompanyProfileConfiguration : IEntityTypeConfiguration<CompanyProfile>
{
    public void Configure(EntityTypeBuilder<CompanyProfile> builder)
    {
        builder.ToTable("company_profile", "internal");

        builder.HasKey(profile => profile.Id);

        builder.Property(profile => profile.Id)
            .HasColumnName("id");

        builder.Property(profile => profile.Name)
            .HasColumnName("name")
            .HasMaxLength(160)
            .IsRequired();

        builder.Property(profile => profile.Tagline)
            .HasColumnName("tagline")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(profile => profile.Definition)
            .HasColumnName("definition")
            .IsRequired();

        builder.Property(profile => profile.Story)
            .HasColumnName("story")
            .IsRequired();

        builder.Property(profile => profile.Mission)
            .HasColumnName("mission")
            .IsRequired(false);

        builder.Property(profile => profile.Vision)
            .HasColumnName("vision")
            .IsRequired(false);

        builder.Property(profile => profile.ValuesJson)
            .HasColumnName("values_json")
            .HasColumnType("jsonb")
            .IsRequired(false);

        builder.Property(profile => profile.IsPublished)
            .HasColumnName("is_published")
            .IsRequired();

        builder.Property(profile => profile.ActiveDraftRevisionId)
            .HasColumnName("active_draft_revision_id")
            .IsRequired(false);

        builder.Property(profile => profile.PublishedRevisionId)
            .HasColumnName("published_revision_id")
            .IsRequired(false);

        builder.Property(profile => profile.PublishedEventId)
            .HasColumnName("published_event_id")
            .IsRequired(false);

        builder.Property(profile => profile.IsArchived)
            .HasColumnName("is_archived")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(profile => profile.RowVersion)
            .HasColumnName("row_version")
            .HasDefaultValue(0L)
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(profile => profile.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(profile => profile.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.HasIndex(profile => profile.IsPublished)
            .IsUnique()
            .HasDatabaseName("ux_company_profile_single_published")
            .HasFilter("is_published = true");

        builder.HasOne(profile => profile.ActiveDraftRevision)
            .WithMany()
            .HasForeignKey(profile => new { profile.Id, profile.ActiveDraftRevisionId })
            .HasPrincipalKey(revision => new { revision.CompanyProfileId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_company_profile_active_draft_revision");

        builder.HasOne(profile => profile.PublishedRevision)
            .WithMany()
            .HasForeignKey(profile => new { profile.Id, profile.PublishedRevisionId })
            .HasPrincipalKey(revision => new { revision.CompanyProfileId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_company_profile_published_revision");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_company_profile_values_json_array",
                "values_json IS NULL OR jsonb_typeof(values_json) = 'array'");
            table.HasCheckConstraint(
                "ck_company_profile_published_pointers_paired",
                WebsiteContentSchemaConstraints.PublishedPointersPaired);
        });
    }
}
