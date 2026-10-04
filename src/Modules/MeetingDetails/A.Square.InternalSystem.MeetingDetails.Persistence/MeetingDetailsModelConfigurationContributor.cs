using A.Square.InternalSystem.MeetingDetails.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.MeetingDetails.Persistence;

public sealed class MeetingDetailsModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ConfigureMeetingDetails(modelBuilder.Entity<MeetingDetailsAggregate>());
        ConfigureNotes(modelBuilder.Entity<MeetingNote>());
        ConfigureDiscussionPoints(modelBuilder.Entity<MeetingDiscussionPoint>());
        ConfigureDecisions(modelBuilder.Entity<MeetingDecision>());
        ConfigureActionItems(modelBuilder.Entity<MeetingActionItem>());
    }

    private static void ConfigureMeetingDetails(EntityTypeBuilder<MeetingDetailsAggregate> entity)
    {
        entity.ToTable("meeting_details", table =>
        {
            table.HasCheckConstraint(
                "ck_meeting_details_updated_at_order",
                """
                updated_at >= created_at
                """);
        });

        entity.HasKey(x => x.Id).HasName("pk_meeting_details");
        entity.Property(x => x.CalendarEntryId).IsRequired();
        entity.Property(x => x.CreatedAt).IsRequired();
        entity.Property(x => x.UpdatedAt).IsRequired();
        entity.Property(x => x.RowVersion).IsConcurrencyToken().IsRequired();

        entity.HasIndex(x => x.CalendarEntryId)
            .IsUnique()
            .HasDatabaseName("uq_meeting_details_calendar_entry_id");
    }

    private static void ConfigureNotes(EntityTypeBuilder<MeetingNote> entity)
    {
        entity.ToTable("meeting_notes", table =>
        {
            table.HasCheckConstraint(
                "ck_meeting_notes_content_canonical",
                """
                content = btrim(content, E' \t\n\r')
                AND char_length(content) BETWEEN 1 AND 4000
                """);

            table.HasCheckConstraint(
                "ck_meeting_notes_display_order_nonnegative",
                """
                display_order >= 0
                """);

            table.HasCheckConstraint(
                "ck_meeting_notes_removed_at_order",
                """
                removed_at IS NULL OR removed_at >= created_at
                """);
        });

        entity.HasKey(x => x.Id).HasName("pk_meeting_notes");
        entity.Property(x => x.Content).HasMaxLength(4000).IsRequired();
        entity.Property(x => x.AuthorEmployeeId).IsRequired();
        entity.Property(x => x.DisplayOrder).IsRequired();
        entity.Property(x => x.CreatedAt).IsRequired();

        entity.HasIndex(x => new { x.MeetingDetailsId, x.DisplayOrder })
            .IsUnique()
            .HasFilter("removed_at IS NULL")
            .HasDatabaseName("ux_meeting_notes_active_order");

        entity.HasOne<MeetingDetailsAggregate>()
            .WithMany()
            .HasForeignKey(x => x.MeetingDetailsId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_meeting_notes_meeting_details");
    }

    private static void ConfigureDiscussionPoints(EntityTypeBuilder<MeetingDiscussionPoint> entity)
    {
        entity.ToTable("meeting_discussion_points", table =>
        {
            table.HasCheckConstraint(
                "ck_meeting_discussion_points_content_canonical",
                """
                content = btrim(content, E' \t\n\r')
                AND char_length(content) BETWEEN 1 AND 2000
                """);

            table.HasCheckConstraint(
                "ck_meeting_discussion_points_display_order_nonnegative",
                """
                display_order >= 0
                """);

            table.HasCheckConstraint(
                "ck_meeting_discussion_points_removed_at_order",
                """
                removed_at IS NULL OR removed_at >= created_at
                """);
        });

        entity.HasKey(x => x.Id).HasName("pk_meeting_discussion_points");
        entity.Property(x => x.Content).HasMaxLength(2000).IsRequired();
        entity.Property(x => x.AuthorEmployeeId).IsRequired();
        entity.Property(x => x.DisplayOrder).IsRequired();
        entity.Property(x => x.CreatedAt).IsRequired();

        entity.HasIndex(x => new { x.MeetingDetailsId, x.DisplayOrder })
            .IsUnique()
            .HasFilter("removed_at IS NULL")
            .HasDatabaseName("ux_meeting_discussion_points_active_order");

        entity.HasOne<MeetingDetailsAggregate>()
            .WithMany()
            .HasForeignKey(x => x.MeetingDetailsId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_meeting_discussion_points_meeting_details");
    }

    private static void ConfigureDecisions(EntityTypeBuilder<MeetingDecision> entity)
    {
        entity.ToTable("meeting_decisions", table =>
        {
            table.HasCheckConstraint(
                "ck_meeting_decisions_content_canonical",
                """
                content = btrim(content, E' \t\n\r')
                AND char_length(content) BETWEEN 1 AND 2000
                """);

            table.HasCheckConstraint(
                "ck_meeting_decisions_display_order_nonnegative",
                """
                display_order >= 0
                """);

            table.HasCheckConstraint(
                "ck_meeting_decisions_removed_at_order",
                """
                removed_at IS NULL OR removed_at >= created_at
                """);
        });

        entity.HasKey(x => x.Id).HasName("pk_meeting_decisions");
        entity.Property(x => x.Content).HasMaxLength(2000).IsRequired();
        entity.Property(x => x.AuthorEmployeeId).IsRequired();
        entity.Property(x => x.DisplayOrder).IsRequired();
        entity.Property(x => x.CreatedAt).IsRequired();

        entity.HasIndex(x => new { x.MeetingDetailsId, x.DisplayOrder })
            .IsUnique()
            .HasFilter("removed_at IS NULL")
            .HasDatabaseName("ux_meeting_decisions_active_order");

        entity.HasOne<MeetingDetailsAggregate>()
            .WithMany()
            .HasForeignKey(x => x.MeetingDetailsId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_meeting_decisions_meeting_details");
    }

    private static void ConfigureActionItems(EntityTypeBuilder<MeetingActionItem> entity)
    {
        entity.ToTable("meeting_action_items", table =>
        {
            table.HasCheckConstraint(
                "ck_meeting_action_items_description_canonical",
                """
                description = btrim(description, E' \t\n\r')
                AND char_length(description) BETWEEN 1 AND 2000
                """);

            table.HasCheckConstraint(
                "ck_meeting_action_items_display_order_nonnegative",
                """
                display_order >= 0
                """);

            table.HasCheckConstraint(
                "ck_meeting_action_items_removed_at_order",
                """
                removed_at IS NULL OR removed_at >= created_at
                """);
        });

        entity.HasKey(x => x.Id).HasName("pk_meeting_action_items");
        entity.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        entity.Property(x => x.AuthorEmployeeId).IsRequired();
        entity.Property(x => x.DisplayOrder).IsRequired();
        entity.Property(x => x.CreatedAt).IsRequired();

        entity.HasIndex(x => new { x.MeetingDetailsId, x.DisplayOrder })
            .IsUnique()
            .HasFilter("removed_at IS NULL")
            .HasDatabaseName("ux_meeting_action_items_active_order");

        entity.HasOne<MeetingDetailsAggregate>()
            .WithMany()
            .HasForeignKey(x => x.MeetingDetailsId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_meeting_action_items_meeting_details");
    }
}
