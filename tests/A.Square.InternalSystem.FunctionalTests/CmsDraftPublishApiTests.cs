using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class CmsDraftPublishApiTests(InternalSystemWebApplicationFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    [Fact]
    public async Task Cms_home_draft_mutate_and_publish_work_without_human_jwt()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        using var client = factory.CreateClient();

        using var firstDraftResponse = await client.GetAsync("/api/v1/cms/home/draft", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, firstDraftResponse.StatusCode);
        var firstDraft = await firstDraftResponse.Content.ReadFromJsonAsync<CmsHomeDraftResponse>(
            JsonOptions,
            cancellationToken);
        Assert.NotNull(firstDraft);
        Assert.NotEqual(Guid.Empty, firstDraft.DraftRevisionId);

        using var secondDraftResponse = await client.GetAsync("/api/v1/cms/home/draft", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, secondDraftResponse.StatusCode);
        var secondDraft = await secondDraftResponse.Content.ReadFromJsonAsync<CmsHomeDraftResponse>(
            JsonOptions,
            cancellationToken);
        Assert.NotNull(secondDraft);
        Assert.Equal(firstDraft.DraftRevisionId, secondDraft.DraftRevisionId);
        Assert.Equal(firstDraft.RowVersion, secondDraft.RowVersion);

        using var staleResponse = await client.PatchAsJsonAsync(
            "/api/v1/cms/home",
            new
            {
                field = "HeroHeadline",
                value = "Stale write",
                draftRevisionId = firstDraft.DraftRevisionId,
                expectedRowVersion = firstDraft.RowVersion - 1,
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, staleResponse.StatusCode);

        const string updatedHeadline = "CMS P0 headline without JWT";
        using var updateResponse = await client.PatchAsJsonAsync(
            "/api/v1/cms/home",
            new
            {
                field = "HeroHeadline",
                value = updatedHeadline,
                draftRevisionId = firstDraft.DraftRevisionId,
                expectedRowVersion = firstDraft.RowVersion,
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updatedDraft = await updateResponse.Content.ReadFromJsonAsync<CmsHomeDraftResponse>(
            JsonOptions,
            cancellationToken);
        Assert.NotNull(updatedDraft);
        Assert.Equal(updatedHeadline, updatedDraft.HeroHeadline);
        Assert.True(updatedDraft.RowVersion > firstDraft.RowVersion);

        var mission = Assert.Single(updatedDraft.Blocks, block => block.BlockKind == "Mission");
        using var blockResponse = await client.PatchAsJsonAsync(
            "/api/v1/cms/home/blocks/Mission",
            new
            {
                field = "Title",
                value = "Updated Mission Title",
                draftRevisionId = updatedDraft.DraftRevisionId,
                expectedRowVersion = updatedDraft.RowVersion,
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, blockResponse.StatusCode);
        var blockDraft = await blockResponse.Content.ReadFromJsonAsync<CmsHomeDraftResponse>(
            JsonOptions,
            cancellationToken);
        Assert.NotNull(blockDraft);
        Assert.Equal(
            "Updated Mission Title",
            Assert.Single(blockDraft.Blocks, block => block.BlockKind == "Mission").Title);
        Assert.NotEqual(mission.Id, Assert.Single(blockDraft.Blocks, block => block.BlockKind == "Mission").Id);
        Assert.NotEqual(updatedDraft.DraftRevisionId, blockDraft.DraftRevisionId);

        using var publishResponse = await client.PostAsJsonAsync(
            "/api/v1/cms/home/publish",
            new
            {
                draftRevisionId = blockDraft.DraftRevisionId,
                expectedRowVersion = blockDraft.RowVersion,
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, publishResponse.StatusCode);

        using var publicHome = await client.GetAsync("/api/v1/home", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, publicHome.StatusCode);
        using var publicDocument = JsonDocument.Parse(await publicHome.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(updatedHeadline, publicDocument.RootElement.GetProperty("heroHeadline").GetString());
        var publicMission = publicDocument.RootElement.GetProperty("homeBlocks").EnumerateArray()
            .Single(block => block.GetProperty("kind").GetString() == "Mission");
        Assert.Equal("Updated Mission Title", publicMission.GetProperty("title").GetString());

        using var nextDraftResponse = await client.GetAsync("/api/v1/cms/home/draft", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, nextDraftResponse.StatusCode);
        var nextDraft = await nextDraftResponse.Content.ReadFromJsonAsync<CmsHomeDraftResponse>(
            JsonOptions,
            cancellationToken);
        Assert.NotNull(nextDraft);
        Assert.NotEqual(blockDraft.DraftRevisionId, nextDraft.DraftRevisionId);
    }

    [Fact]
    public async Task Cms_company_draft_is_reachable_without_authentication()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/cms/company/draft", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.True(document.RootElement.TryGetProperty("draftRevisionId", out _));
        Assert.True(document.RootElement.TryGetProperty("rowVersion", out _));
        Assert.True(document.RootElement.TryGetProperty("values", out var values));
        Assert.NotEqual(JsonValueKind.Undefined, values.ValueKind);
        Assert.True(values.GetArrayLength() > 0);
        Assert.True(values[0].TryGetProperty("id", out _));
    }

    private sealed record CmsHomeBlockResponse(Guid Id, string BlockKind, string Title, string Description, int DisplayOrder);

    private sealed record CmsHomeDraftResponse(
        Guid RootId,
        Guid DraftRevisionId,
        long RowVersion,
        string? HeroHeadline,
        string? HeroBody,
        IReadOnlyList<CmsHomeBlockResponse> Blocks);
}
