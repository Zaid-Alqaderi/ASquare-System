using A.Square.InternalSystem.Careers.Domain;
using A.Square.InternalSystem.Organization.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Careers.Persistence;

public sealed class CareerOpportunityConfiguration : IEntityTypeConfiguration<CareerOpportunity>
{
    public void Configure(EntityTypeBuilder<CareerOpportunity> builder)
    {
        builder.ToTable("career_opportunities", "internal");

        builder.HasKey(opportunity => opportunity.Id);

        builder.Property(opportunity => opportunity.Id)
            .HasColumnName("id");

        builder.Property(opportunity => opportunity.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        builder.Property(opportunity => opportunity.Title)
            .HasColumnName("title")
            .HasMaxLength(160)
            .IsRequired();

        builder.Property(opportunity => opportunity.Slug)
            .HasColumnName("slug")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(opportunity => opportunity.Summary)
            .HasColumnName("summary")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(opportunity => opportunity.Description)
            .HasColumnName("description")
            .IsRequired();

        builder.Property(opportunity => opportunity.EngagementType)
            .HasColumnName("engagement_type")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(opportunity => opportunity.Status)
            .HasColumnName("status")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(opportunity => opportunity.PublishedAt)
            .HasColumnName("published_at")
            .IsRequired(false);

        builder.Property(opportunity => opportunity.Deadline)
            .HasColumnName("deadline")
            .IsRequired(false);

        builder.Property(opportunity => opportunity.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.Property(opportunity => opportunity.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(opportunity => opportunity.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.Property(opportunity => opportunity.RowVersion)
            .HasColumnName("row_version")
            .IsConcurrencyToken()
            .IsRequired();

        builder.HasOne<Department>()
            .WithMany()
            .HasForeignKey(opportunity => opportunity.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(opportunity => opportunity.Slug)
            .IsUnique()
            .HasDatabaseName("ix_career_opportunities_slug");

        builder.HasIndex(opportunity => opportunity.DepartmentId)
            .HasDatabaseName("ix_career_opportunities_department_id");

        builder.HasIndex(opportunity => new
        {
            opportunity.Status,
            opportunity.PublishedAt,
            opportunity.Deadline,
        })
            .HasDatabaseName("ix_career_opportunities_status_published_at_deadline");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_career_opportunities_display_order_nonnegative",
                "display_order >= 0");
            table.HasCheckConstraint(
                "ck_career_opportunities_slug_kebab",
                "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
            table.HasCheckConstraint(
                "ck_career_opportunities_status",
                "status IN ('Draft', 'Open', 'Closed', 'Archived')");
            table.HasCheckConstraint(
                "ck_career_opportunities_engagement_type",
                "engagement_type IN ('internship', 'full-time', 'part-time', 'contract')");
        });
    }
}
