using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Website.Content.Domain;

/// <summary>
/// Operational settings of the public Main Website: intake gates, maintenance mode, SEO/branding values and the one
/// global availability schedule. A singleton row (<see cref="MainSiteKey"/>); the intake gates replace the former
/// <c>Submissions:*:Enabled</c> host options, so they can be changed at runtime without a restart.
/// </summary>
public sealed class WebsiteSettings : IOptimisticallyConcurrent
{
    public const string MainSiteKey = "main";

    public Guid Id { get; set; }

    public required string SiteKey { get; set; }

    public string? MetadataDescription { get; set; }

    /// <summary>Gate for public service requests.</summary>
    public bool AllowSubmissions { get; set; }

    public bool AllowMeetings { get; set; }

    /// <summary>Gate for public career applications.</summary>
    public bool AllowCareers { get; set; }

    public bool MaintenanceMode { get; set; }

    /// <summary>jsonb object: platform key to absolute URL.</summary>
    public string SocialLinksJson { get; set; } = "{}";

    public string? AnalyticsId { get; set; }

    public bool RobotsIndexingEnabled { get; set; }

    public string? LogoUrl { get; set; }

    public string? FaviconUrl { get; set; }

    /// <summary>IANA zone the availability schedule is expressed in.</summary>
    public required string TimeZoneId { get; set; }

    /// <summary>jsonb array of <see cref="AvailabilityWindow"/>: the single global schedule.</summary>
    public string AvailabilityWindowsJson { get; set; } = "[]";

    /// <summary>How many days ahead, today included, the public calendar offers.</summary>
    public int BookingHorizonDays { get; set; } = AvailabilitySchedule.DefaultBookingHorizonDays;

    public Guid RowVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
