using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.VendorDirectory.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.VendorDirectory.Persistence;

public sealed class VendorDirectoryModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ConfigureVendors(modelBuilder.Entity<Vendor>());
        ConfigureContacts(modelBuilder.Entity<VendorContact>());
        ConfigureOfferings(modelBuilder.Entity<VendorServiceOffering>());
        ConfigureLinks(modelBuilder.Entity<VendorLink>());
    }

    private static void ConfigureVendors(EntityTypeBuilder<Vendor> entity)
    {
        entity.ToTable("vendors", table =>
        {
            table.HasCheckConstraint(
                "ck_vendors_status",
                "status IN ('Active', 'Inactive')");
            table.HasCheckConstraint(
                "ck_vendors_display_name_nonempty",
                "btrim(display_name) <> ''");
            table.HasCheckConstraint(
                "ck_vendors_category_nonempty",
                "btrim(category) <> ''");
            table.HasCheckConstraint(
                "ck_vendors_archive_pair",
                """
                (archived_at IS NULL AND archived_by_employee_id IS NULL)
                OR
                (archived_at IS NOT NULL AND archived_by_employee_id IS NOT NULL)
                """);
            table.HasCheckConstraint(
                "ck_vendors_timestamp_chronology",
                """
                updated_at >= created_at
                AND (archived_at IS NULL OR archived_at >= created_at)
                AND (archived_at IS NULL OR updated_at >= archived_at)
                """);
        });
        entity.HasKey(vendor => vendor.Id).HasName("pk_vendors");
        entity.Property(vendor => vendor.OwningDepartmentId).IsRequired();
        entity.Property(vendor => vendor.DisplayName).HasMaxLength(255).IsRequired();
        entity.Property(vendor => vendor.Category).HasMaxLength(128).IsRequired();
        entity.Property(vendor => vendor.Description).HasMaxLength(4000);
        entity.Property(vendor => vendor.Address).HasMaxLength(1000);
        entity.Property(vendor => vendor.InternalNotes).HasMaxLength(4000);
        entity.Property(vendor => vendor.Status).HasMaxLength(16).IsRequired();
        entity.Property(vendor => vendor.RowVersion).IsConcurrencyToken();
        entity.Ignore(vendor => vendor.IsArchived);
        entity.HasIndex(vendor => new { vendor.Status, vendor.Category, vendor.DisplayName })
            .HasDatabaseName("ix_vendors_status_category_display_name");
        entity.HasIndex(vendor => vendor.ArchivedAt)
            .HasDatabaseName("ix_vendors_archived_at");
        entity.HasIndex(vendor => new { vendor.OwningDepartmentId, vendor.Status, vendor.DisplayName })
            .HasDatabaseName("ix_vendors_owning_department_id_status_display_name");
        entity.HasMany(vendor => vendor.Contacts)
            .WithOne(contact => contact.Vendor)
            .HasForeignKey(contact => contact.VendorId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_vendor_contacts_vendor");
        entity.HasMany(vendor => vendor.ServiceOfferings)
            .WithOne(offering => offering.Vendor)
            .HasForeignKey(offering => offering.VendorId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_vendor_service_offerings_vendor");
        entity.HasMany(vendor => vendor.Links)
            .WithOne(link => link.Vendor)
            .HasForeignKey(link => link.VendorId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_vendor_links_vendor");
    }

    private static void ConfigureContacts(EntityTypeBuilder<VendorContact> entity)
    {
        entity.ToTable("vendor_contacts", table =>
        {
            table.HasCheckConstraint(
                "ck_vendor_contacts_full_name_nonempty",
                "btrim(full_name) <> ''");
            table.HasCheckConstraint(
                "ck_vendor_contacts_timestamp_chronology",
                """
                updated_at >= created_at
                AND (removed_at IS NULL OR removed_at >= created_at)
                AND (removed_at IS NULL OR updated_at >= removed_at)
                """);
        });
        entity.HasKey(contact => contact.Id).HasName("pk_vendor_contacts");
        entity.Property(contact => contact.FullName).HasMaxLength(255).IsRequired();
        entity.Property(contact => contact.JobTitle).HasMaxLength(255);
        entity.Property(contact => contact.Email).HasMaxLength(320);
        entity.Property(contact => contact.PhoneNumber).HasMaxLength(64);
        entity.Ignore(contact => contact.IsActive);
        // Composite unique key so EF does not collapse this with the active-lookup index on VendorId alone.
        entity.HasIndex(contact => new { contact.VendorId, contact.IsPrimary })
            .IsUnique()
            .HasFilter("is_primary = true AND removed_at IS NULL")
            .HasDatabaseName("ux_vendor_contacts_primary_per_vendor");
        entity.HasIndex(contact => contact.VendorId)
            .HasFilter("removed_at IS NULL")
            .HasDatabaseName("ix_vendor_contacts_active_vendor_id");
    }

    private static void ConfigureOfferings(EntityTypeBuilder<VendorServiceOffering> entity)
    {
        entity.ToTable("vendor_service_offerings", table =>
        {
            table.HasCheckConstraint(
                "ck_vendor_service_offerings_service_name_nonempty",
                "btrim(service_name) <> ''");
        });
        entity.HasKey(offering => offering.Id).HasName("pk_vendor_service_offerings");
        entity.Property(offering => offering.ServiceName).HasMaxLength(255).IsRequired();
        entity.Property(offering => offering.Description).HasMaxLength(4000);
        entity.Ignore(offering => offering.IsActive);
        entity.HasIndex(offering => offering.VendorId)
            .HasFilter("removed_at IS NULL")
            .HasDatabaseName("ix_vendor_service_offerings_active_vendor_id");
    }

    private static void ConfigureLinks(EntityTypeBuilder<VendorLink> entity)
    {
        entity.ToTable("vendor_links", table =>
        {
            table.HasCheckConstraint(
                "ck_vendor_links_link_type_nonempty",
                "btrim(link_type) <> ''");
            table.HasCheckConstraint(
                "ck_vendor_links_https_url",
                "url ~* '^https://'");
        });
        entity.HasKey(link => link.Id).HasName("pk_vendor_links");
        entity.Property(link => link.LinkType).HasMaxLength(64).IsRequired();
        entity.Property(link => link.Url).HasMaxLength(2048).IsRequired();
        entity.Ignore(link => link.IsActive);
        entity.HasIndex(link => link.VendorId)
            .HasFilter("removed_at IS NULL")
            .HasDatabaseName("ix_vendor_links_active_vendor_id");
    }
}
