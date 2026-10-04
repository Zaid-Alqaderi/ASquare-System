using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class ContactCatalogEntryConfiguration : IEntityTypeConfiguration<ContactCatalogEntry>
{
    public void Configure(EntityTypeBuilder<ContactCatalogEntry> builder)
    {
        builder.ToTable("contact_catalog_entries", "internal");

        builder.HasKey(entry => entry.Id);

        builder.Property(entry => entry.Id)
            .HasColumnName("id");

        builder.Property(entry => entry.ContactCatalogRevisionId)
            .HasColumnName("contact_catalog_revision_id")
            .IsRequired();

        builder.Property(entry => entry.ContactChannelId)
            .HasColumnName("contact_channel_id")
            .IsRequired();

        builder.Property(entry => entry.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.HasOne<ContactCatalogRevision>()
            .WithMany()
            .HasForeignKey(entry => entry.ContactCatalogRevisionId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasOne<ContactChannel>()
            .WithMany()
            .HasForeignKey(entry => entry.ContactChannelId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(entry => new { entry.ContactCatalogRevisionId, entry.DisplayOrder })
            .IsUnique()
            .HasDatabaseName("ux_contact_catalog_entries_revision_display_order");

        builder.HasIndex(entry => new { entry.ContactCatalogRevisionId, entry.ContactChannelId })
            .IsUnique()
            .HasDatabaseName("ux_contact_catalog_entries_revision_channel");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_contact_catalog_entries_display_order",
                WebsiteContentSchemaConstraints.DisplayOrderBounds));
    }
}
