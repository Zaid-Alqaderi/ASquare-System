using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Submissions.Persistence;

public sealed class MeetingTypeConfiguration : IEntityTypeConfiguration<MeetingType>
{
    private static readonly DateTimeOffset SeedCreatedAt =
        new(2026, 9, 16, 0, 0, 0, TimeSpan.Zero);

    public void Configure(EntityTypeBuilder<MeetingType> builder)
    {
        builder.ToTable("meeting_types", "internal");

        builder.HasKey(type => type.Id);

        builder.Property(type => type.Id)
            .HasColumnName("id");

        builder.Property(type => type.Code)
            .HasColumnName("code")
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(type => type.Name)
            .HasColumnName("name")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(type => type.IsActive)
            .HasColumnName("is_active")
            .IsRequired();

        builder.Property(type => type.CreatedAt)
            .HasColumnName("created_at")
            .IsRequired();

        builder.HasIndex(type => type.Code)
            .IsUnique()
            .HasDatabaseName("ux_meeting_types_code");

        builder.HasData(
            new MeetingType
            {
                Id = MeetingTypeSeedIds.General,
                Code = MeetingBookingMeetingTypes.General,
                Name = "General",
                IsActive = true,
                CreatedAt = SeedCreatedAt,
            },
            new MeetingType
            {
                Id = MeetingTypeSeedIds.Project,
                Code = MeetingBookingMeetingTypes.Project,
                Name = "Project",
                IsActive = true,
                CreatedAt = SeedCreatedAt,
            },
            new MeetingType
            {
                Id = MeetingTypeSeedIds.Partnership,
                Code = MeetingBookingMeetingTypes.Partnership,
                Name = "Partnership",
                IsActive = true,
                CreatedAt = SeedCreatedAt,
            },
            new MeetingType
            {
                Id = MeetingTypeSeedIds.Service,
                Code = MeetingBookingMeetingTypes.Service,
                Name = "Service",
                IsActive = true,
                CreatedAt = SeedCreatedAt,
            });
    }
}
