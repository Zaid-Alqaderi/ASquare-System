using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class HomeContentBlockRevisionConfiguration : IEntityTypeConfiguration<HomeContentBlockRevision>
{
    public void Configure(EntityTypeBuilder<HomeContentBlockRevision> builder)
    {
        builder.ToTable("home_content_block_revisions", "internal");

        builder.HasKey(block => block.Id);

        builder.Property(block => block.Id)
            .HasColumnName("id");

        builder.Property(block => block.HomePageContentRevisionId)
            .HasColumnName("home_page_content_revision_id")
            .IsRequired();

        builder.Property(block => block.BlockKind)
            .HasColumnName("block_kind")
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(block => block.Title)
            .HasColumnName("title")
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(block => block.Description)
            .HasColumnName("description")
            .HasMaxLength(8000)
            .IsRequired();

        builder.Property(block => block.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.HasOne<HomePageContentRevision>()
            .WithMany()
            .HasForeignKey(block => block.HomePageContentRevisionId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired();

        builder.HasIndex(block => new { block.HomePageContentRevisionId, block.DisplayOrder })
            .IsUnique()
            .HasDatabaseName("ux_home_content_block_revisions_revision_display_order");

        builder.HasIndex(block => new { block.HomePageContentRevisionId, block.BlockKind })
            .IsUnique()
            .HasDatabaseName("ux_home_content_block_revisions_revision_block_kind");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint(
                "ck_home_content_block_revisions_block_kind",
                "block_kind IN ('Mission', 'Ecosystem', 'GivingBack', 'CallToAction')");
            table.HasCheckConstraint(
                "ck_home_content_block_revisions_title_nonempty",
                "length(btrim(title)) > 0");
            table.HasCheckConstraint(
                "ck_home_content_block_revisions_display_order",
                WebsiteContentSchemaConstraints.DisplayOrderBounds);
        });
    }
}
