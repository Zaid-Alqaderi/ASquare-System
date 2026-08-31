using System.Net.Http.Json;
using A.Square.InternalApi.Modules.Departments.Application;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;

namespace A.Square.InternalApi.IntegrationTests;

[Collection(InternalPostgreSqlCollection.Name)]
public sealed class Wp5ServiceManagementTests
{
    private readonly InternalPostgreSqlFixture _fixture;
    private readonly ITestOutputHelper _testOutputHelper;

    public Wp5ServiceManagementTests(InternalPostgreSqlFixture fixture, ITestOutputHelper testOutputHelper)
    {
        _fixture = fixture;
        _testOutputHelper = testOutputHelper;
    }

    [Fact]
    public async Task Can_List_Services_By_Department()
    {
        await using var harness = await InternalPostgreSqlHarness.CreateAsync(
            _fixture.Container.GetConnectionString());
        var client = harness.Client;

        Guid departmentId;
        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<A.Square.PublicApi.Persistence.PublicWebsiteDbContext>();
            var dept = await db.Set<A.Square.PublicApi.Modules.Departments.Domain.Department>().FirstAsync(x => x.Slug == "it-solutions");
            departmentId = dept.Id;
        }

        var response = await client.GetAsync($"/api/internal/v1/departments/{departmentId}/services");
        response.EnsureSuccessStatusCode();

        var list = await response.Content.ReadFromJsonAsync<IReadOnlyList<InternalServiceListItemDto>>();
        list.Should().NotBeNull();
    }

    [Fact]
    public async Task Can_Create_And_Update_Service()
    {
        await using var harness = await InternalPostgreSqlHarness.CreateAsync(
            _fixture.Container.GetConnectionString());
        var client = harness.Client;

        Guid departmentId;
        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<A.Square.PublicApi.Persistence.PublicWebsiteDbContext>();
            var dept = await db.Set<A.Square.PublicApi.Modules.Departments.Domain.Department>().FirstAsync(x => x.Slug == "event-coordination");
            departmentId = dept.Id;
        }

        // Create
        var createCommand = new CreateServiceRootCommand(
            departmentId,
            "event-management-system",
            "Event Management System",
            "A description",
            1);

        var createResponse = await client.PostAsJsonAsync($"/api/internal/v1/departments/{departmentId}/services", createCommand);
        if (!createResponse.IsSuccessStatusCode)
        {
            var content = await createResponse.Content.ReadAsStringAsync();
            throw new Exception($"Create Failed. Status Code: {createResponse.StatusCode}, Content: {content}");
        }

        var created = await createResponse.Content.ReadFromJsonAsync<InternalServiceDetailDto>();
        created.Should().NotBeNull();
        created!.Slug.Should().Be("event-management-system");
        created.IsPublished.Should().BeFalse();
        created.ActiveDraft.Should().NotBeNull();

        // Update Draft
        var updateCommand = new SaveServiceDraftCommand(
            created.RowVersion,
            "Event Management System - Updated",
            "A description 2");

        var updateResponse = await client.PutAsJsonAsync($"/api/internal/v1/departments/services/{created.Id}/draft", updateCommand);
        updateResponse.EnsureSuccessStatusCode();

        var updated = await updateResponse.Content.ReadFromJsonAsync<InternalServiceDetailDto>();
        updated.Should().NotBeNull();
        updated!.Title.Should().Be("Event Management System - Updated");
        updated.RowVersion.Should().BeGreaterThan(created.RowVersion);

        // Publish
        var publishCommand = new PublishServiceCommand(updated.RowVersion, updated.ActiveDraft!.RevisionId);
        var publishResponse = await client.PostAsJsonAsync($"/api/internal/v1/departments/services/{created.Id}/publish", publishCommand);
        publishResponse.EnsureSuccessStatusCode();

        var published = await publishResponse.Content.ReadFromJsonAsync<InternalServiceDetailDto>();
        published.Should().NotBeNull();
        published!.IsPublished.Should().BeTrue();

        // Unpublish
        var unpublishCommand = new UnpublishServiceCommand(published.RowVersion);
        var unpublishResponse = await client.PostAsJsonAsync($"/api/internal/v1/departments/services/{created.Id}/unpublish", unpublishCommand);
        unpublishResponse.EnsureSuccessStatusCode();

        var unpublished = await unpublishResponse.Content.ReadFromJsonAsync<InternalServiceDetailDto>();
        unpublished.Should().NotBeNull();
        unpublished!.IsPublished.Should().BeFalse();

        // Archive
        var archiveCommand = new ArchiveServiceCommand(unpublished.RowVersion);
        var archiveResponse = await client.PostAsJsonAsync($"/api/internal/v1/departments/services/{created.Id}/archive", archiveCommand);
        archiveResponse.EnsureSuccessStatusCode();

        var archived = await archiveResponse.Content.ReadFromJsonAsync<InternalServiceDetailDto>();
        archived.Should().NotBeNull();
        archived!.IsArchived.Should().BeTrue();
    }
}
