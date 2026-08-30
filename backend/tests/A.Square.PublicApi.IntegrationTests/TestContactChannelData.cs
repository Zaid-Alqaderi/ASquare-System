using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Modules.CompanyContent.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.PublicApi.IntegrationTests;

internal static class TestContactChannelData
{
    public static async Task UnpublishAllAsync(PublicWebsiteDbContext dbContext)
    {
        var channels = await dbContext.Set<ContactChannel>().ToListAsync(CancellationToken.None);
        foreach (var channel in channels)
        {
            channel.IsPublished = false;
        }

        await dbContext.SaveChangesAsync(CancellationToken.None);
    }

    public static ContactChannel Create(
        Guid id,
        string canonicalKey,
        string channelType,
        string label,
        string value,
        string? url,
        bool isPublished,
        int displayOrder) =>
        new()
        {
            Id = id,
            CompanyProfileId = CompanyProfileSeedData.PublishedProfileId,
            CanonicalChannelKey = canonicalKey,
            ChannelType = channelType,
            Label = label,
            Value = value,
            Url = url,
            IsPublished = isPublished,
            DisplayOrder = displayOrder,
            CreatedAt = CompanyProfileSeedData.SeedTimestamp,
            UpdatedAt = CompanyProfileSeedData.SeedTimestamp,
        };
}
