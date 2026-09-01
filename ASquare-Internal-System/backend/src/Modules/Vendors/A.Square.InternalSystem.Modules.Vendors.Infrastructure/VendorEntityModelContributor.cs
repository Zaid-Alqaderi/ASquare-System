using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Vendors.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Modules.Vendors.Infrastructure;

public sealed class VendorEntityModelContributor : IEntityModelContributor
{
    public void ApplyConfigurations(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Vendor>(entity =>
        {
            entity.ToTable("vendors", table => table.HasCheckConstraint(
                "ck_vendors_values",
                "length(display_name) > 0 AND length(category) > 0 AND status IN ('Active', 'Inactive', 'Archived') AND ((status = 'Archived' AND archived_at IS NOT NULL AND archived_by_employee_id IS NOT NULL) OR (status <> 'Archived' AND archived_at IS NULL AND archived_by_employee_id IS NULL))"));
            entity.HasKey(vendor => vendor.Id);
            entity.Property(vendor => vendor.Id).HasColumnName("id");
            entity.Property(vendor => vendor.DisplayName).HasColumnName("display_name").HasMaxLength(255).IsRequired();
            entity.Property(vendor => vendor.Category).HasColumnName("category").HasMaxLength(128).IsRequired();
            entity.Property(vendor => vendor.Description).HasColumnName("description").HasMaxLength(4000);
            entity.Property(vendor => vendor.Address).HasColumnName("address").HasMaxLength(1000);
            entity.Property(vendor => vendor.InternalNotes).HasColumnName("internal_notes").HasMaxLength(4000);
            entity.Property(vendor => vendor.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16).IsRequired();
            entity.Property(vendor => vendor.CreatedByEmployeeId).HasColumnName("created_by_employee_id");
            entity.Property(vendor => vendor.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(vendor => vendor.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.Property(vendor => vendor.ArchivedAt).HasColumnName("archived_at");
            entity.Property(vendor => vendor.ArchivedByEmployeeId).HasColumnName("archived_by_employee_id");
            entity.Property(vendor => vendor.RowVersion).HasColumnName("row_version").IsConcurrencyToken().HasDefaultValue(1L);
            entity.HasOne<Employee>().WithMany().HasForeignKey(vendor => vendor.CreatedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(vendor => vendor.ArchivedByEmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(vendor => new { vendor.Status, vendor.Category, vendor.DisplayName });
        });

        modelBuilder.Entity<VendorContact>(entity =>
        {
            entity.ToTable("vendor_contacts", table => table.HasCheckConstraint(
                "ck_vendor_contacts_values",
                "length(full_name) > 0"));
            entity.HasKey(contact => contact.Id);
            entity.Property(contact => contact.Id).HasColumnName("id");
            entity.Property(contact => contact.VendorId).HasColumnName("vendor_id");
            entity.Property(contact => contact.FullName).HasColumnName("full_name").HasMaxLength(255).IsRequired();
            entity.Property(contact => contact.JobTitle).HasColumnName("job_title").HasMaxLength(255);
            entity.Property(contact => contact.Email).HasColumnName("email").HasMaxLength(320);
            entity.Property(contact => contact.PhoneNumber).HasColumnName("phone_number").HasMaxLength(64);
            entity.Property(contact => contact.IsPrimary).HasColumnName("is_primary").IsRequired();
            entity.Property(contact => contact.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(contact => contact.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.HasOne(contact => contact.Vendor).WithMany(vendor => vendor.Contacts).HasForeignKey(contact => contact.VendorId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(contact => contact.VendorId).IsUnique().HasFilter("is_primary = true");
        });

        modelBuilder.Entity<VendorServiceOffering>(entity =>
        {
            entity.ToTable("vendor_service_offerings", table => table.HasCheckConstraint(
                "ck_vendor_service_offerings_values",
                "length(service_name) > 0"));
            entity.HasKey(offering => offering.Id);
            entity.Property(offering => offering.Id).HasColumnName("id");
            entity.Property(offering => offering.VendorId).HasColumnName("vendor_id");
            entity.Property(offering => offering.ServiceName).HasColumnName("service_name").HasMaxLength(255).IsRequired();
            entity.Property(offering => offering.Description).HasColumnName("description").HasMaxLength(4000);
            entity.Property(offering => offering.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.HasOne(offering => offering.Vendor).WithMany(vendor => vendor.ServiceOfferings).HasForeignKey(offering => offering.VendorId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(offering => offering.VendorId);
        });

        modelBuilder.Entity<VendorLink>(entity =>
        {
            entity.ToTable("vendor_links", table => table.HasCheckConstraint(
                "ck_vendor_links_values",
                "length(link_type) > 0 AND url ~* '^https://'"));
            entity.HasKey(link => link.Id);
            entity.Property(link => link.Id).HasColumnName("id");
            entity.Property(link => link.VendorId).HasColumnName("vendor_id");
            entity.Property(link => link.LinkType).HasColumnName("link_type").HasMaxLength(64).IsRequired();
            entity.Property(link => link.Url).HasColumnName("url").HasMaxLength(2048).IsRequired();
            entity.Property(link => link.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.HasOne(link => link.Vendor).WithMany(vendor => vendor.Links).HasForeignKey(link => link.VendorId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(link => link.VendorId);
        });
    }
}
