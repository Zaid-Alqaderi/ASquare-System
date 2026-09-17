using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Services.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Services.Persistence;

public sealed class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> builder)
    {
        builder.ToTable("services", "internal");

        builder.HasKey(service => service.Id);

        builder.Property(service => service.Id)
            .HasColumnName("id");

        builder.Property(service => service.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        builder.Property(service => service.Slug)
            .HasColumnName("slug")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(service => service.Title)
            .HasColumnName("title")
            .HasMaxLength(160)
            .IsRequired();

        builder.Property(service => service.Description)
            .HasColumnName("description")
            .IsRequired();

        builder.Property(service => service.IsPublished)
            .HasColumnName("is_published")
            .IsRequired();

        builder.Property(service => service.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.Property(service => service.ActiveDraftRevisionId)
            .HasColumnName("active_draft_revision_id")
            .IsRequired(false);

        builder.Property(service => service.PublishedRevisionId)
            .HasColumnName("published_revision_id")
            .IsRequired(false);

        builder.Property(service => service.PublishedEventId)
            .HasColumnName("published_event_id")
            .IsRequired(false);

        builder.Property(service => service.IsArchived)
            .HasColumnName("is_archived")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(service => service.RowVersion)
            .HasColumnName("row_version")
            .HasDefaultValue(0L)
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(service => service.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(service => service.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.HasOne<Department>()
            .WithMany()
            .HasForeignKey(service => service.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasAlternateKey(service => new { service.Id, service.DepartmentId })
            .HasName("ak_services_id_department_id");

        builder.HasIndex(service => new { service.DepartmentId, service.Slug })
            .IsUnique()
            .HasDatabaseName("ux_services_department_id_slug");

        builder.HasIndex(service => new
        {
            service.DepartmentId,
            service.IsPublished,
            service.DisplayOrder,
        })
            .HasDatabaseName("ix_services_department_id_is_published_display_order");

        builder.HasOne(service => service.ActiveDraftRevision)
            .WithMany()
            .HasForeignKey(service => new { service.Id, service.ActiveDraftRevisionId })
            .HasPrincipalKey(revision => new { revision.ServiceId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_services_active_draft_revision");

        builder.HasOne(service => service.PublishedRevision)
            .WithMany()
            .HasForeignKey(service => new { service.Id, service.PublishedRevisionId })
            .HasPrincipalKey(revision => new { revision.ServiceId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_services_published_revision");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_services_display_order_nonnegative",
                "display_order >= 0");
            table.HasCheckConstraint(
                "ck_services_slug_kebab",
                "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
            table.HasCheckConstraint(
                "ck_services_published_pointers_paired",
                WebsiteContentSchemaConstraints.PublishedPointersPaired);
        });
    }
}
