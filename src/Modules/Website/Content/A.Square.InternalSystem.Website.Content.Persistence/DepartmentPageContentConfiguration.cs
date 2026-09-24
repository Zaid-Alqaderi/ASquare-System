using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class DepartmentPageContentConfiguration : IEntityTypeConfiguration<DepartmentPageContent>
{
    public void Configure(EntityTypeBuilder<DepartmentPageContent> builder)
    {
        builder.ToTable("website_departments", "internal");

        builder.HasKey(department => department.Id);

        builder.Property(department => department.Id)
            .HasColumnName("id");

        builder.Property(department => department.OrganizationDepartmentId)
            .HasColumnName("organization_department_id")
            .IsRequired();

        builder.HasOne<Department>()
            .WithMany()
            .HasForeignKey(department => department.OrganizationDepartmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired()
            .HasConstraintName("fk_website_departments_organization_department");

        builder.HasIndex(department => department.OrganizationDepartmentId)
            .IsUnique()
            .HasDatabaseName("ux_website_departments_organization_department_id");

        builder.Property(department => department.Name)
            .HasColumnName("name")
            .HasMaxLength(160)
            .IsRequired();

        builder.Property(department => department.Slug)
            .HasColumnName("slug")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(department => department.PublicRouteKey)
            .HasColumnName("public_route_key")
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

        builder.Property(department => department.ActiveDraftRevisionId)
            .HasColumnName("active_draft_revision_id")
            .IsRequired(false);

        builder.Property(department => department.PublishedRevisionId)
            .HasColumnName("published_revision_id")
            .IsRequired(false);

        builder.Property(department => department.PublishedEventId)
            .HasColumnName("published_event_id")
            .IsRequired(false);

        builder.Property(department => department.IsArchived)
            .HasColumnName("is_archived")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(department => department.RowVersion)
            .HasColumnName("row_version")
            .HasDefaultValue(0L)
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(department => department.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(department => department.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.HasIndex(department => department.Slug)
            .IsUnique()
            .HasDatabaseName("ix_website_departments_slug");

        builder.HasIndex(department => new { department.IsPublished, department.DisplayOrder })
            .HasDatabaseName("ix_website_departments_is_published_display_order");

        builder.HasIndex(department => department.PublicRouteKey)
            .IsUnique()
            .HasDatabaseName("ux_website_departments_public_route_key");

        builder.HasOne(department => department.ActiveDraftRevision)
            .WithMany()
            .HasForeignKey(department => new { department.Id, department.ActiveDraftRevisionId })
            .HasPrincipalKey(revision => new { revision.DepartmentId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_website_departments_active_draft_revision");

        builder.HasOne(department => department.PublishedRevision)
            .WithMany()
            .HasForeignKey(department => new { department.Id, department.PublishedRevisionId })
            .HasPrincipalKey(revision => new { revision.DepartmentId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_website_departments_published_revision");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_website_departments_display_order_nonnegative",
                "display_order >= 0");
            table.HasCheckConstraint(
                "ck_website_departments_slug_kebab",
                "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
            table.HasCheckConstraint(
                "ck_website_departments_public_route_key",
                "public_route_key IN ('it', 'marketing', 'event-planning')");
            table.HasCheckConstraint(
                "ck_website_departments_published_pointers_paired",
                WebsiteContentSchemaConstraints.PublishedPointersPaired);
        });
    }
}
