using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class ContactChannelConfiguration : IEntityTypeConfiguration<ContactChannel>
{
    public void Configure(EntityTypeBuilder<ContactChannel> builder)
    {
        builder.ToTable("contact_channels", "internal");

        builder.HasKey(channel => channel.Id);

        builder.Property(channel => channel.Id)
            .HasColumnName("id");

        builder.Property(channel => channel.CompanyProfileId)
            .HasColumnName("company_profile_id")
            .IsRequired();

        builder.Property(channel => channel.CanonicalChannelKey)
            .HasColumnName("canonical_channel_key")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(channel => channel.ChannelType)
            .HasColumnName("channel_type")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(channel => channel.Label)
            .HasColumnName("label")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(channel => channel.Value)
            .HasColumnName("value")
            .HasMaxLength(255)
            .IsRequired();

        builder.Property(channel => channel.Url)
            .HasColumnName("url")
            .HasMaxLength(2048)
            .IsRequired(false);

        builder.Property(channel => channel.IsPublished)
            .HasColumnName("is_published")
            .IsRequired();

        builder.Property(channel => channel.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.Property(channel => channel.ActiveDraftRevisionId)
            .HasColumnName("active_draft_revision_id")
            .IsRequired(false);

        builder.Property(channel => channel.PublishedRevisionId)
            .HasColumnName("published_revision_id")
            .IsRequired(false);

        builder.Property(channel => channel.PublishedEventId)
            .HasColumnName("published_event_id")
            .IsRequired(false);

        builder.Property(channel => channel.IsArchived)
            .HasColumnName("is_archived")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(channel => channel.RowVersion)
            .HasColumnName("row_version")
            .HasDefaultValue(0L)
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(channel => channel.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.Property(channel => channel.UpdatedAt)
            .HasColumnName("updated_at")
            .IsRequired();

        builder.HasOne<CompanyProfile>()
            .WithMany()
            .HasForeignKey(channel => channel.CompanyProfileId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasOne(channel => channel.ActiveDraftRevision)
            .WithMany()
            .HasForeignKey(channel => new { channel.Id, channel.ActiveDraftRevisionId })
            .HasPrincipalKey(revision => new { revision.ContactChannelId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_contact_channels_active_draft_revision");

        builder.HasOne(channel => channel.PublishedRevision)
            .WithMany()
            .HasForeignKey(channel => new { channel.Id, channel.PublishedRevisionId })
            .HasPrincipalKey(revision => new { revision.ContactChannelId, revision.Id })
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false)
            .HasConstraintName("fk_contact_channels_published_revision");

        builder.HasIndex(channel => new
        {
            channel.CompanyProfileId,
            channel.IsPublished,
            channel.DisplayOrder,
        })
            .HasDatabaseName("ix_contact_channels_profile_public_order");

        builder.HasIndex(channel => channel.CanonicalChannelKey)
            .IsUnique()
            .HasDatabaseName("ux_contact_channels_canonical_channel_key");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_contact_channels_channel_type",
                "channel_type IN ('email', 'phone', 'social', 'address')");

            table.HasCheckConstraint(
                "ck_contact_channels_display_order_nonnegative",
                "display_order >= 0");

            table.HasCheckConstraint(
                "ck_contact_channels_url_scheme",
                "url IS NULL OR "
                + "(channel_type = 'email' AND url ~ '^mailto:[^[:space:][:cntrl:]]+$') OR "
                + "(channel_type = 'phone' AND url ~ '^tel:[^[:space:][:cntrl:]]+$') OR "
                + "(channel_type IN ('social', 'address') AND url ~ '^https://[^/?#[:space:][:cntrl:]]+([/?#][^[:space:][:cntrl:]]*)?$')");

            table.HasCheckConstraint(
                "ck_contact_channels_published_pointers_paired",
                WebsiteContentSchemaConstraints.PublishedPointersPaired);
        });
    }
}
