using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class CompanyValueRevisionConfiguration : IEntityTypeConfiguration<CompanyValueRevision>
{
    public void Configure(EntityTypeBuilder<CompanyValueRevision> builder)
    {
        builder.ToTable("company_value_revisions", "internal");

        builder.HasKey(value => value.Id);

        builder.Property(value => value.Id)
            .HasColumnName("id");

        builder.Property(value => value.CompanyProfileRevisionId)
            .HasColumnName("company_profile_revision_id")
            .IsRequired();

        builder.Property(value => value.Title)
            .HasColumnName("title")
            .HasMaxLength(160)
            .IsRequired();

        builder.Property(value => value.Description)
            .HasColumnName("description")
            .HasMaxLength(4000)
            .IsRequired();

        builder.Property(value => value.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.HasOne<CompanyProfileRevision>()
            .WithMany()
            .HasForeignKey(value => value.CompanyProfileRevisionId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(value => new { value.CompanyProfileRevisionId, value.DisplayOrder })
            .IsUnique()
            .HasDatabaseName("ux_company_value_revisions_revision_display_order");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_company_value_revisions_title_nonempty",
                "length(btrim(title)) > 0");
            table.HasCheckConstraint(
                "ck_company_value_revisions_display_order",
                WebsiteContentSchemaConstraints.DisplayOrderBounds);
        });
    }
}
