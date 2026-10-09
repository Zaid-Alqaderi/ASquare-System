using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class CmsContactChannelsApiTests(InternalSystemWebApplicationFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    // Seeded ids from WebsitePublishedContentReferenceData (internal to the CMS infrastructure assembly).
    private static readonly Guid EmailChannelId = Guid.Parse("33333333-3333-3333-3333-333333333301");

    private static readonly Guid InstagramChannelId = Guid.Parse("33333333-3333-3333-3333-333333333302");

    [Fact]
    public async Task Cms_contact_channel_list_requires_authentication()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/cms/contact/channels", cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Cms_contact_channel_list_returns_ids_and_published_content_for_ceo()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var ceo = await SeedCeoAsync("CMS Channel List CEO");
        using var client = Client(ceo);

        using var response = await client.GetAsync("/api/v1/cms/contact/channels", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(JsonValueKind.Array, document.RootElement.ValueKind);

        var email = document.RootElement.EnumerateArray().Single(item =>
            item.GetProperty("id").GetGuid() == EmailChannelId);
        foreach (var property in new[]
                 {
                     "id", "channelType", "label", "value", "url", "canonicalChannelKey", "displayOrder",
                     "isPublished", "hasActiveDraft", "rowVersion",
                 })
        {
            Assert.True(email.TryGetProperty(property, out _), $"Missing property '{property}'.");
        }

        Assert.False(string.IsNullOrWhiteSpace(email.GetProperty("label").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(email.GetProperty("value").GetString()));
        Assert.True(email.GetProperty("isPublished").GetBoolean());
        Assert.NotEqual(Guid.Empty, email.GetProperty("rowVersion").GetGuid());

        var channels = document.RootElement.EnumerateArray().ToList();
        Assert.Contains(channels, item =>
            item.GetProperty("id").GetGuid() == InstagramChannelId);
        var displayOrders = channels.Select(item => item.GetProperty("displayOrder").GetInt32()).ToList();
        Assert.Equal(displayOrders.Order().ToList(), displayOrders);
    }

    [Fact]
    public async Task Cms_contact_channel_edit_and_publish_can_be_driven_from_the_list()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var ceo = await SeedCeoAsync("CMS Channel Flow CEO");
        using var client = Client(ceo);

        var channelId = InstagramChannelId;
        var listed = await ListChannelsAsync(client, cancellationToken);
        Assert.Contains(listed, channel => channel.Id == channelId);

        using var draftResponse = await client.GetAsync(
            $"/api/v1/cms/contact/channels/{channelId}/draft",
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, draftResponse.StatusCode);
        var draft = await draftResponse.Content.ReadFromJsonAsync<CmsChannelDraftResponse>(
            JsonOptions,
            cancellationToken);
        Assert.NotNull(draft);
        Assert.Equal(channelId, draft.RootId);

        var afterDraft = Assert.Single(await ListChannelsAsync(client, cancellationToken), c => c.Id == channelId);
        Assert.True(afterDraft.HasActiveDraft);

        var newUrl = $"https://example.test/{Guid.NewGuid():N}";
        using var staleResponse = await client.PatchAsJsonAsync(
            $"/api/v1/cms/contact/channels/{channelId}",
            new
            {
                field = "url",
                value = newUrl,
                draftRevisionId = draft.DraftRevisionId,
                expectedRowVersion = Guid.NewGuid(),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, staleResponse.StatusCode);

        using var updateResponse = await client.PatchAsJsonAsync(
            $"/api/v1/cms/contact/channels/{channelId}",
            new
            {
                field = "url",
                value = newUrl,
                draftRevisionId = draft.DraftRevisionId,
                expectedRowVersion = draft.RowVersion,
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<CmsChannelDraftResponse>(
            JsonOptions,
            cancellationToken);
        Assert.NotNull(updated);
        Assert.Equal(newUrl, updated.Url);

        // Unpublished draft edits must not leak into the list's published content.
        var beforePublish = Assert.Single(await ListChannelsAsync(client, cancellationToken), c => c.Id == channelId);
        Assert.NotEqual(newUrl, beforePublish.Url);

        using var publishResponse = await client.PostAsJsonAsync(
            $"/api/v1/cms/contact/channels/{channelId}/publish",
            new
            {
                draftRevisionId = updated.DraftRevisionId,
                expectedRowVersion = updated.RowVersion,
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, publishResponse.StatusCode);

        var afterPublish = Assert.Single(await ListChannelsAsync(client, cancellationToken), c => c.Id == channelId);
        Assert.Equal(newUrl, afterPublish.Url);
        Assert.False(afterPublish.HasActiveDraft);
        Assert.True(afterPublish.IsPublished);
        Assert.NotEqual(beforePublish.RowVersion, afterPublish.RowVersion);
    }

    private static async Task<IReadOnlyList<CmsChannelListItemResponse>> ListChannelsAsync(
        HttpClient client,
        CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync("/api/v1/cms/contact/channels", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var channels = await response.Content.ReadFromJsonAsync<List<CmsChannelListItemResponse>>(
            JsonOptions,
            cancellationToken);
        Assert.NotNull(channels);
        return channels;
    }

    private HttpClient Client(SeededCeo employee)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", employee.AccessToken);
        return client;
    }

    private async Task<SeededCeo> SeedCeoAsync(string displayName)
    {
        await factory.EnsureIdentitySeedAsync(TestContext.Current.CancellationToken);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var issuer = scope.ServiceProvider.GetRequiredService<IHumanAccessTokenIssuer>();
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N")[..8],
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = displayName,
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = now,
            ActivatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        };
        database.Employees.Add(employee);
        database.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            IdentityProvider = HumanAccess.TemporaryProvider,
            TenantId = null,
            SubjectId = employee.Id.ToString("D"),
            LinkedAt = now,
        });

        var activeCeoAssignments = await database.EmployeeRoleAssignments
            .Where(item => item.RoleId == FoundationReferenceData.Roles.CeoId && item.EndedAt == null)
            .ToListAsync(TestContext.Current.CancellationToken);
        activeCeoAssignments.ForEach(item => item.EndedAt = now);

        database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            RoleId = FoundationReferenceData.Roles.CeoId,
            ScopeDepartmentId = null,
            StartedAt = now,
            AssignedByEmployeeId = employee.Id,
            CreatedAt = now,
        });
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return new SeededCeo(employee.Id, issuer.Issue(employee.Id, now));
    }

    private sealed record SeededCeo(Guid EmployeeId, string AccessToken);

    private sealed record CmsChannelListItemResponse(
        Guid Id,
        string ChannelType,
        string Label,
        string Value,
        string? Url,
        string? CanonicalChannelKey,
        int DisplayOrder,
        bool IsPublished,
        bool HasActiveDraft,
        Guid RowVersion);

    private sealed record CmsChannelDraftResponse(
        Guid RootId,
        Guid DraftRevisionId,
        Guid RowVersion,
        string ChannelType,
        string Label,
        string Value,
        string? Url,
        string? CanonicalChannelKey,
        int DisplayOrder);
}
