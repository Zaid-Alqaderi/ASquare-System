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
public sealed class CmsDraftPublishApiTests(InternalSystemWebApplicationFactory factory)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    [Fact]
    public async Task Cms_home_draft_requires_authentication()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/v1/cms/home/draft", cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Cms_home_draft_mutate_and_publish_work_for_ceo()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var ceo = await SeedCeoAsync("CMS Home CEO");
        using var client = Client(ceo);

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
                expectedRowVersion = Guid.NewGuid(),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, staleResponse.StatusCode);

        const string updatedHeadline = "CMS P0 headline as CEO";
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
        Assert.NotEqual(firstDraft.RowVersion, updatedDraft.RowVersion);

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
    public async Task Cms_company_draft_is_reachable_for_ceo()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var ceo = await SeedCeoAsync("CMS Company CEO");
        using var client = Client(ceo);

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
        var employeeId = Guid.NewGuid();
        var employee = new Employee
        {
            Id = employeeId,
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

    private sealed record CmsHomeBlockResponse(Guid Id, string BlockKind, string Title, string Description, int DisplayOrder);

    private sealed record CmsHomeDraftResponse(
        Guid RootId,
        Guid DraftRevisionId,
        Guid RowVersion,
        string? HeroHeadline,
        string? HeroBody,
        IReadOnlyList<CmsHomeBlockResponse> Blocks);
}
