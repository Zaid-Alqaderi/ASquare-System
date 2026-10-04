using System.Security.Cryptography;
using System.Text;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Services.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.ServiceManagement.Seeding;

/// <summary>
/// Development-only seeder that publishes the WP14 baseline sample services and service catalogs.
/// Website.Submissions owns the Services write path, so this replaces the service seeding that
/// previously lived in the Website.Cms published-content seeder.
/// </summary>
public sealed class ServicesDevelopmentSeeder(
    IInternalSystemDbSession dbContext,
    TimeProvider timeProvider)
{
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        if (now == default)
        {
            now = ServicesDevelopmentSeedData.SeedTimestamp;
        }

        var firstServiceId = ServicesDevelopmentSeedData.Services[0].Id;
        var alreadyPublished = await dbContext.Set<Service>()
            .AnyAsync(
                service =>
                    service.Id == firstServiceId
                    && service.IsPublished
                    && service.PublishedRevisionId != null,
                cancellationToken);
        if (alreadyPublished)
        {
            return;
        }

        foreach (var seed in ServicesDevelopmentSeedData.Services)
        {
            if (!await dbContext.Set<Service>().AnyAsync(entity => entity.Id == seed.Id, cancellationToken))
            {
                dbContext.Set<Service>().Add(CreateServiceRoot(seed, now));
            }
        }

        foreach (var seed in ServicesDevelopmentSeedData.ServiceCatalogs)
        {
            if (!await dbContext.Set<ServiceCatalog>().AnyAsync(entity => entity.Id == seed.Id, cancellationToken))
            {
                dbContext.Set<ServiceCatalog>().Add(CreateServiceCatalogRoot(seed, now));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var seed in ServicesDevelopmentSeedData.Services)
        {
            if (!await dbContext.Set<ServiceRevision>().AnyAsync(
                    revision => revision.Id == seed.RevisionId,
                    cancellationToken))
            {
                dbContext.Set<ServiceRevision>().Add(CreateServiceRevision(seed, now));
            }

            if (!await dbContext.Set<ServicePublicationEvent>().AnyAsync(
                    publication => publication.Id == seed.EventId,
                    cancellationToken))
            {
                dbContext.Set<ServicePublicationEvent>().Add(CreateServiceEvent(seed, now));
            }
        }

        foreach (var seed in ServicesDevelopmentSeedData.ServiceCatalogs)
        {
            if (!await dbContext.Set<ServiceCatalogRevision>().AnyAsync(
                    revision => revision.Id == seed.RevisionId,
                    cancellationToken))
            {
                dbContext.Set<ServiceCatalogRevision>().Add(CreateServiceCatalogRevision(seed, now));
                dbContext.Set<ServiceCatalogEntry>().AddRange(CreateServiceCatalogEntries(seed));
            }

            if (!await dbContext.Set<ServiceCatalogPublicationEvent>().AnyAsync(
                    publication => publication.Id == seed.EventId,
                    cancellationToken))
            {
                dbContext.Set<ServiceCatalogPublicationEvent>().Add(CreateServiceCatalogEvent(seed, now));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var seed in ServicesDevelopmentSeedData.Services)
        {
            var service = await dbContext.Set<Service>()
                .SingleAsync(entity => entity.Id == seed.Id, cancellationToken);
            service.Title = seed.Title;
            service.Description = seed.Description;
            service.Slug = seed.Slug;
            service.DisplayOrder = seed.DisplayOrder;
            service.IsPublished = true;
            service.IsArchived = false;
            service.PublishedRevisionId = seed.RevisionId;
            service.PublishedEventId = seed.EventId;
            service.UpdatedAt = now;
        }

        foreach (var seed in ServicesDevelopmentSeedData.ServiceCatalogs)
        {
            var catalog = await dbContext.Set<ServiceCatalog>()
                .SingleAsync(entity => entity.Id == seed.Id, cancellationToken);
            catalog.IsArchived = false;
            catalog.PublishedRevisionId = seed.RevisionId;
            catalog.PublishedEventId = seed.EventId;
            catalog.UpdatedAt = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static Service CreateServiceRoot(ServicesDevelopmentSeedData.ServiceSeed seed, DateTimeOffset now) =>
        new()
        {
            Id = seed.Id,
            DepartmentId = seed.OrganizationDepartmentId,
            Slug = seed.Slug,
            Title = seed.Title,
            Description = seed.Description,
            IsPublished = false,
            DisplayOrder = seed.DisplayOrder,
            IsArchived = false,
            CreatedAt = now,
            UpdatedAt = now,
        };

    private static ServiceRevision CreateServiceRevision(
        ServicesDevelopmentSeedData.ServiceSeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.RevisionId,
            ServiceId = seed.Id,
            SchemaVersion = 1,
            ContentChecksum = Sha256Hex(seed.Title, seed.Description),
            Title = seed.Title,
            Description = seed.Description,
            CreatedAt = now,
        };

    private static ServiceCatalog CreateServiceCatalogRoot(
        ServicesDevelopmentSeedData.ServiceCatalogSeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.Id,
            DepartmentId = seed.OrganizationDepartmentId,
            IsArchived = false,
            CreatedAt = now,
            UpdatedAt = now,
        };

    private static ServiceCatalogRevision CreateServiceCatalogRevision(
        ServicesDevelopmentSeedData.ServiceCatalogSeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.RevisionId,
            ServiceCatalogId = seed.Id,
            DepartmentId = seed.OrganizationDepartmentId,
            SchemaVersion = 1,
            ContentChecksum = Sha256Hex(seed.Id.ToString("D"), seed.OrganizationDepartmentId.ToString("D")),
            CreatedAt = now,
        };

    private static IEnumerable<ServiceCatalogEntry> CreateServiceCatalogEntries(
        ServicesDevelopmentSeedData.ServiceCatalogSeed seed) =>
        seed.ServiceIds.Select((serviceId, index) => new ServiceCatalogEntry
        {
            Id = seed.EntryIds[index],
            ServiceCatalogRevisionId = seed.RevisionId,
            DepartmentId = seed.OrganizationDepartmentId,
            ServiceId = serviceId,
            DisplayOrder = index,
        });

    private static ServicePublicationEvent CreateServiceEvent(
        ServicesDevelopmentSeedData.ServiceSeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.EventId,
            ServiceId = seed.Id,
            ServiceRevisionId = seed.RevisionId,
            ActorKind = PublicationActorKinds.SystemBaseline,
            SystemActorCode = ServicesDevelopmentSeedData.SystemActorCode,
            BaselineId = ServicesDevelopmentSeedData.BaselineId,
            BaselinePayloadSha256 = ServicesDevelopmentSeedData.BaselinePayloadSha256,
            CorrelationId = ServicesDevelopmentSeedData.CorrelationId,
            PublishedAt = now,
        };

    private static ServiceCatalogPublicationEvent CreateServiceCatalogEvent(
        ServicesDevelopmentSeedData.ServiceCatalogSeed seed,
        DateTimeOffset now) =>
        new()
        {
            Id = seed.EventId,
            ServiceCatalogId = seed.Id,
            ServiceCatalogRevisionId = seed.RevisionId,
            ActorKind = PublicationActorKinds.SystemBaseline,
            SystemActorCode = ServicesDevelopmentSeedData.SystemActorCode,
            BaselineId = ServicesDevelopmentSeedData.BaselineId,
            BaselinePayloadSha256 = ServicesDevelopmentSeedData.BaselinePayloadSha256,
            CorrelationId = ServicesDevelopmentSeedData.CorrelationId,
            PublishedAt = now,
        };

    private static string Sha256Hex(params string[] parts)
    {
        var payload = string.Join('\n', parts);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }
}
