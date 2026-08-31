using System.Net;
using System.Net.Http.Json;
using A.Square.InternalApi.Modules.Careers.Application;
using A.Square.PublicApi.Modules.Careers.Domain;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

using Xunit.Abstractions;

namespace A.Square.InternalApi.IntegrationTests;

[Collection(InternalPostgreSqlCollection.Name)]
public sealed class Wp4CareerOpportunityTests
{
    private readonly InternalPostgreSqlFixture _fixture;
    private readonly ITestOutputHelper _testOutputHelper;

    public Wp4CareerOpportunityTests(InternalPostgreSqlFixture fixture, ITestOutputHelper testOutputHelper)
    {
        _fixture = fixture;
        _testOutputHelper = testOutputHelper;
    }

    [Fact]
    public async Task Can_List_Career_Opportunities()
    {
        // Arrange
        await using var harness = await InternalPostgreSqlHarness.CreateAsync(_fixture.Container.GetConnectionString());
        var client = harness.Client;

        // Act
        var response = await client.GetAsync("/api/internal/v1/career-opportunities?page=1&pageSize=10");

        // Assert
        if (!response.IsSuccessStatusCode)
        {
            var content = await response.Content.ReadAsStringAsync();
            throw new Exception($"Status Code: {response.StatusCode}, Content: {content}");
        }
        var page = await response.Content.ReadFromJsonAsync<InternalCareerOpportunityPageDto>();
        page.Should().NotBeNull();
        page!.Items.Should().NotBeNull();
    }

    [Fact]
    public async Task Can_Create_And_Update_Career_Opportunity()
    {
        await using var harness = await InternalPostgreSqlHarness.CreateAsync(_fixture.Container.GetConnectionString());
        var client = harness.Client;
        Guid departmentId;

        // Get existing department ID
        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<A.Square.PublicApi.Persistence.PublicWebsiteDbContext>();
            var dept = await db.Set<A.Square.PublicApi.Modules.Departments.Domain.Department>().FirstAsync(x => x.Slug == "marketing");
            departmentId = dept.Id;
        }

        // Create
        var createCommand = new CreateCareerOpportunityCommand(
            departmentId,
            "Senior Backend Engineer",
            "senior-backend",
            "A summary",
            "A description",
            "full-time",
            null,
            1);

        var createResponse = await client.PostAsJsonAsync("/api/internal/v1/career-opportunities", createCommand);
        if (!createResponse.IsSuccessStatusCode)
        {
            var content = await createResponse.Content.ReadAsStringAsync();
            throw new Exception($"Create Failed. Status Code: {createResponse.StatusCode}, Content: {content}");
        }

        var created = await createResponse.Content.ReadFromJsonAsync<InternalCareerOpportunityDetailDto>();
        created.Should().NotBeNull();
        created!.Slug.Should().Be("senior-backend");
        created.Status.Should().Be("Draft");

        // Update
        var updateCommand = new UpdateCareerOpportunityCommand(
            created.Version,
            departmentId,
            "Senior Backend Engineer - Updated",
            "senior-backend-updated",
            "A summary 2",
            "A description 2",
            "full-time",
            null,
            2);

        var updateResponse = await client.PutAsJsonAsync($"/api/internal/v1/career-opportunities/{created.Id}", updateCommand);
        updateResponse.EnsureSuccessStatusCode();

        var updated = await updateResponse.Content.ReadFromJsonAsync<InternalCareerOpportunityDetailDto>();
        updated.Should().NotBeNull();
        updated!.Slug.Should().Be("senior-backend-updated");
        updated.Version.Should().BeGreaterThan(created.Version);
    }
}
