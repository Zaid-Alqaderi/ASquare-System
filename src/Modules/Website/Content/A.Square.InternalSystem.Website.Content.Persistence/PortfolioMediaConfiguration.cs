using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class PortfolioMediaConfiguration : IEntityTypeConfiguration<PortfolioMedia>
{
    public void Configure(EntityTypeBuilder<PortfolioMedia> builder)
    {
        builder.ToTable("portfolio_media", "internal");

        builder.HasKey(media => media.Id);

        builder.Property(media => media.Id)
            .HasColumnName("id");

        builder.Property(media => media.PortfolioItemId)
            .HasColumnName("portfolio_item_id")
            .IsRequired();

        builder.Property(media => media.StorageKey)
            .HasColumnName("storage_key")
            .HasMaxLength(512)
            .IsRequired();

        builder.Property(media => media.MediaType)
            .HasColumnName("media_type")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(media => media.AltText)
            .HasColumnName("alt_text")
            .HasMaxLength(250)
            .IsRequired();

        builder.Property(media => media.DisplayOrder)
            .HasColumnName("display_order")
            .IsRequired();

        builder.Property(media => media.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.HasOne<PortfolioItem>()
            .WithMany()
            .HasForeignKey(media => media.PortfolioItemId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();

        builder.HasIndex(media => new
        {
            media.PortfolioItemId,
            media.DisplayOrder,
        })
            .HasDatabaseName("ix_portfolio_media_item_id_display_order");

        builder.ToTable(table =>
            table.HasCheckConstraint(
                "ck_portfolio_media_display_order_nonnegative",
                "display_order >= 0"));
    }
}
