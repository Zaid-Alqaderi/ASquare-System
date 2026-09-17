using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class PortfolioItemConfiguration : IEntityTypeConfiguration<PortfolioItem>
{
    public void Configure(EntityTypeBuilder<PortfolioItem> builder)
    {
        builder.ToTable("portfolio_items", "internal");

        builder.HasKey(item => item.Id);

        builder.Property(item => item.Id)
            .HasColumnName("id");

        builder.Property(item => item.OrganizationDepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        builder.Property(item => item.Title)
            .HasColumnName("title")
            .HasMaxLength(160)
            .IsRequired();

        builder.Property(item => item.Summary)
            .HasColumnName("summary")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(item => item.Details)
            .HasColumnName("details")
            .IsRequired();

        builder.Property(item => item.ExternalUrl)
            .HasColumnName("external_url")
            .HasMaxLength(2048)
            .IsRequired(false);

        builder.Property(item => item.CompletedOn)
            .HasColumnName("completed_on")
            .HasColumnType("date")
            .IsRequired(false);

        builder.Property(item => item.IsFeatured)
            .HasColumnName("is_featured")
            .IsRequired();

        builder.Property(item => item.IsPublished)
            .HasColumnName("is_published")
            .IsRequired();

        builder.Property(item => item.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.Property(item => item.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(item => item.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.HasOne<Department>()
            .WithMany()
            .HasForeignKey(item => item.OrganizationDepartmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(item => new
        {
            item.OrganizationDepartmentId,
            item.IsPublished,
            item.DisplayOrder,
        })
            .HasDatabaseName("ix_portfolio_items_department_id_is_published_display_order");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_portfolio_items_display_order_nonnegative",
                "display_order >= 0");
            table.HasCheckConstraint(
                "ck_portfolio_items_external_url_https",
                "external_url IS NULL OR external_url ~ '^https://[^/?#[:space:][:cntrl:]]+([/?#][^[:space:][:cntrl:]]*)?$'");
        });
    }
}
