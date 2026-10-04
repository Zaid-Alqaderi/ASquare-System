using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Website.Content.Persistence;

public sealed class WebsiteSettingsConfiguration : IEntityTypeConfiguration<WebsiteSettings>
{
    public static readonly Guid SeedId = new("5a1b0e0c-7d2e-4c11-9a51-3f6d2b7c1001");

    private static readonly Guid SeedRowVersion = new("5a1b0e0c-7d2e-4c11-9a51-3f6d2b7c1002");

    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 9, 27, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Monday to Friday, 09:00 to 17:00: what the public site used to hard-code.</summary>
    private const string SeedAvailabilityWindowsJson =
        """[{"dayOfWeek":1,"start":"09:00","end":"17:00"},{"dayOfWeek":2,"start":"09:00","end":"17:00"},{"dayOfWeek":3,"start":"09:00","end":"17:00"},{"dayOfWeek":4,"start":"09:00","end":"17:00"},{"dayOfWeek":5,"start":"09:00","end":"17:00"}]""";

    public void Configure(EntityTypeBuilder<WebsiteSettings> builder)
    {
        builder.ToTable("website_settings", "internal");

        builder.HasKey(settings => settings.Id);

        builder.Property(settings => settings.Id).HasColumnName("id");

        builder.Property(settings => settings.SiteKey)
            .HasColumnName("site_key")
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(settings => settings.MetadataDescription)
            .HasColumnName("metadata_description")
            .HasMaxLength(500)
            .IsRequired(false);

        builder.Property(settings => settings.AllowSubmissions).HasColumnName("allow_submissions").IsRequired();
        builder.Property(settings => settings.AllowMeetings).HasColumnName("allow_meetings").IsRequired();
        builder.Property(settings => settings.AllowCareers).HasColumnName("allow_careers").IsRequired();
        builder.Property(settings => settings.MaintenanceMode).HasColumnName("maintenance_mode").IsRequired();

        builder.Property(settings => settings.SocialLinksJson)
            .HasColumnName("social_links_json")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(settings => settings.AnalyticsId)
            .HasColumnName("analytics_id")
            .HasMaxLength(64)
            .IsRequired(false);

        builder.Property(settings => settings.RobotsIndexingEnabled)
            .HasColumnName("robots_indexing_enabled")
            .IsRequired();

        builder.Property(settings => settings.LogoUrl)
            .HasColumnName("logo_url")
            .HasMaxLength(2048)
            .IsRequired(false);

        builder.Property(settings => settings.FaviconUrl)
            .HasColumnName("favicon_url")
            .HasMaxLength(2048)
            .IsRequired(false);

        builder.Property(settings => settings.TimeZoneId)
            .HasColumnName("time_zone_id")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(settings => settings.AvailabilityWindowsJson)
            .HasColumnName("availability_windows_json")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(settings => settings.BookingHorizonDays)
            .HasColumnName("booking_horizon_days")
            .HasDefaultValue(AvailabilitySchedule.DefaultBookingHorizonDays)
            .IsRequired();

        builder.Property(settings => settings.RowVersion)
            .HasColumnName("row_version")
            .IsConcurrencyToken()
            .IsRequired();

        builder.Property(settings => settings.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(settings => settings.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.HasIndex(settings => settings.SiteKey)
            .IsUnique()
            .HasDatabaseName("ux_website_settings_site_key");

        builder.ToTable(table =>
        {
            table.HasCheckConstraint("ck_website_settings_singleton", "site_key = 'main'");
            table.HasCheckConstraint(
                "ck_website_settings_social_links_object",
                "jsonb_typeof(social_links_json) = 'object'");
            table.HasCheckConstraint(
                "ck_website_settings_availability_array",
                "jsonb_typeof(availability_windows_json) = 'array'");
            table.HasCheckConstraint(
                "ck_website_settings_booking_horizon_days",
                $"booking_horizon_days BETWEEN {AvailabilitySchedule.MinBookingHorizonDays} AND {AvailabilitySchedule.MaxBookingHorizonDays}");
        });

        // Fail closed: every intake channel starts closed until an operator opens it in the panel. Indexing stays on,
        // as the public site has always behaved.
        builder.HasData(new WebsiteSettings
        {
            Id = SeedId,
            SiteKey = WebsiteSettings.MainSiteKey,
            AllowSubmissions = false,
            AllowMeetings = false,
            AllowCareers = false,
            MaintenanceMode = false,
            SocialLinksJson = "{}",
            RobotsIndexingEnabled = true,
            TimeZoneId = "Asia/Amman",
            AvailabilityWindowsJson = SeedAvailabilityWindowsJson,
            BookingHorizonDays = AvailabilitySchedule.DefaultBookingHorizonDays,
            RowVersion = SeedRowVersion,
            CreatedAt = SeedCreatedAt,
            UpdatedAt = SeedCreatedAt,
        });
    }
}
