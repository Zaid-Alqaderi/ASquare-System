using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class ContactChannelRevisionConfiguration : IEntityTypeConfiguration<ContactChannelRevision>
{
    public void Configure(EntityTypeBuilder<ContactChannelRevision> builder)
    {
        builder.ToTable("contact_channel_revisions", "internal");

        builder.HasKey(revision => revision.Id);

        builder.Property(revision => revision.Id)
            .HasColumnName("id");

        builder.Property(revision => revision.ContactChannelId)
            .HasColumnName("contact_channel_id")
            .IsRequired();

        builder.Property(revision => revision.SchemaVersion)
            .HasColumnName("schema_version")
            .IsRequired();

        builder.Property(revision => revision.ContentChecksum)
            .HasColumnName("content_checksum")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(revision => revision.ChannelType)
            .HasColumnName("channel_type")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(revision => revision.Label)
            .HasColumnName("label")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(revision => revision.Value)
            .HasColumnName("value")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(revision => revision.Url)
            .HasColumnName("url")
            .HasMaxLength(2048)
            .IsRequired(false);

        builder.Property(revision => revision.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(revision => revision.CreatedByTenantId)
            .HasColumnName("created_by_tenant_id")
            .IsRequired(false);

        builder.Property(revision => revision.CreatedByObjectId)
            .HasColumnName("created_by_object_id")
            .IsRequired(false);

        builder.HasOne<ContactChannel>()
            .WithMany()
            .HasForeignKey(revision => revision.ContactChannelId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasAlternateKey(revision => new { revision.ContactChannelId, revision.Id })
            .HasName("ak_contact_channel_revisions_contact_channel_id_id");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_contact_channel_revisions_schema_version",
                WebsiteContentSchemaConstraints.SchemaVersionAtLeastOne);
            table.HasCheckConstraint(
                "ck_contact_channel_revisions_channel_type",
                "channel_type IN ('email', 'phone', 'social', 'address')");
            table.HasCheckConstraint(
                "ck_contact_channel_revisions_url_scheme",
                "url IS NULL OR "
                + "(channel_type = 'email' AND url ~ '^mailto:[^[:space:][:cntrl:]]+$') OR "
                + "(channel_type = 'phone' AND url ~ '^tel:[^[:space:][:cntrl:]]+$') OR "
                + "(channel_type IN ('social', 'address') AND url ~ '^https://[^/?#[:space:][:cntrl:]]+([/?#][^[:space:][:cntrl:]]*)?$')");
        });
    }
}
