using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class DepartmentFeatureRevisionConfiguration : IEntityTypeConfiguration<DepartmentFeatureRevision>
{
    public void Configure(EntityTypeBuilder<DepartmentFeatureRevision> builder)
    {
        builder.ToTable("department_feature_revisions", "internal");

        builder.HasKey(feature => feature.Id);

        builder.Property(feature => feature.Id)
            .HasColumnName("id");

        builder.Property(feature => feature.DepartmentRevisionId)
            .HasColumnName("department_revision_id")
            .IsRequired();

        builder.Property(feature => feature.Title)
            .HasColumnName("title")
            .HasMaxLength(160)
            .IsRequired();

        builder.Property(feature => feature.Description)
            .HasColumnName("description")
            .HasMaxLength(4000)
            .IsRequired(false);

        builder.Property(feature => feature.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.HasOne<DepartmentRevision>()
            .WithMany()
            .HasForeignKey(feature => feature.DepartmentRevisionId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(feature => new { feature.DepartmentRevisionId, feature.DisplayOrder })
            .IsUnique()
            .HasDatabaseName("ux_department_feature_revisions_revision_display_order");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_department_feature_revisions_title_nonempty",
                "length(btrim(title)) > 0");
            table.HasCheckConstraint(
                "ck_department_feature_revisions_description_nonempty",
                "description IS NULL OR description ~ '[^[:space:]]'");
            table.HasCheckConstraint(
                "ck_department_feature_revisions_display_order",
                WebsiteContentSchemaConstraints.DisplayOrderBounds);
        });
    }
}
