using A.Square.PublicApi.Modules.Departments.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.PublicApi.Modules.Departments.Infrastructure;

internal sealed class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ToTable("departments");

        builder.HasKey(department => department.Id);

        builder.Property(department => department.Id)
            .HasColumnName("id");

        builder.Property(department => department.Name)
            .HasColumnName("name")
            .HasMaxLength(160)
            .IsRequired();

        builder.Property(department => department.Slug)
            .HasColumnName("slug")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(department => department.Summary)
            .HasColumnName("summary")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(department => department.Description)
            .HasColumnName("description")
            .IsRequired();

        builder.Property(department => department.IsPublished)
            .HasColumnName("is_published")
            .IsRequired();

        builder.Property(department => department.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.Property(department => department.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(department => department.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.HasIndex(department => department.Slug)
            .IsUnique()
            .HasDatabaseName("ix_departments_slug");

        builder.HasIndex(department => new { department.IsPublished, department.DisplayOrder })
            .HasDatabaseName("ix_departments_is_published_display_order");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_departments_display_order_nonnegative",
                "display_order >= 0"));

        builder.HasData(
            new Department
            {
                Id = DepartmentSeedData.ItSolutionsId,
                Name = DepartmentSeedData.ItSolutionsName,
                Slug = DepartmentSeedData.ItSolutionsSlug,
                Summary = DepartmentSeedData.ItSolutionsSummary,
                Description = DepartmentSeedData.ItSolutionsDescription,
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new Department
            {
                Id = DepartmentSeedData.EventCoordinationId,
                Name = DepartmentSeedData.EventCoordinationName,
                Slug = DepartmentSeedData.EventCoordinationSlug,
                Summary = DepartmentSeedData.EventCoordinationSummary,
                Description = DepartmentSeedData.EventCoordinationDescription,
                IsPublished = true,
                DisplayOrder = 2,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new Department
            {
                Id = DepartmentSeedData.MarketingId,
                Name = DepartmentSeedData.MarketingName,
                Slug = DepartmentSeedData.MarketingSlug,
                Summary = DepartmentSeedData.MarketingSummary,
                Description = DepartmentSeedData.MarketingDescription,
                IsPublished = true,
                DisplayOrder = 3,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new Department
            {
                Id = DepartmentSeedData.UnpublishedId,
                Name = DepartmentSeedData.UnpublishedName,
                Slug = DepartmentSeedData.UnpublishedSlug,
                Summary = DepartmentSeedData.UnpublishedSummary,
                Description = DepartmentSeedData.UnpublishedDescription,
                IsPublished = false,
                DisplayOrder = 0,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });
    }
}
