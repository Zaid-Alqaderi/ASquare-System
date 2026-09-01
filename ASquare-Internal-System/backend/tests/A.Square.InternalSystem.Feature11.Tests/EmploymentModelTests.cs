using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Employment.Domain;
using A.Square.InternalSystem.Modules.Employment.Infrastructure;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Feature11.Tests;

public sealed class EmploymentModelTests
{
    [Fact]
    public void Employment_model_maps_history_and_enforces_active_assignment_indexes()
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql("Host=unused;Database=unused;Username=unused;Password=unused")
            .Options;
        using var dbContext = new InternalSystemDbContext(
            options,
            [new FoundationEntityModelContributor(), new EmploymentEntityModelContributor()]);

        Assert.Equal("employee_job_assignments", dbContext.Model.FindEntityType(typeof(EmployeeJobAssignment))?.GetTableName());
        Assert.Equal("employee_status_history", dbContext.Model.FindEntityType(typeof(EmployeeStatusHistory))?.GetTableName());
        Assert.Equal("employment_change_sets", dbContext.Model.FindEntityType(typeof(EmploymentChangeSet))?.GetTableName());
        Assert.Equal("organizational_groups", dbContext.Model.FindEntityType(typeof(OrganizationalGroup))?.GetTableName());
        Assert.Equal("organizational_group_memberships", dbContext.Model.FindEntityType(typeof(OrganizationalGroupMembership))?.GetTableName());

        var jobEntity = dbContext.Model.FindEntityType(typeof(EmployeeJobAssignment));
        Assert.Contains(jobEntity!.GetIndexes(), index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual([nameof(EmployeeJobAssignment.EmployeeId)]));

        var groupEntity = dbContext.Model.FindEntityType(typeof(OrganizationalGroupMembership));
        Assert.Contains(groupEntity!.GetIndexes(), index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual([
                nameof(OrganizationalGroupMembership.OrganizationalGroupId),
                nameof(OrganizationalGroupMembership.EmployeeId)]));
    }

    [Fact]
    public void DbContext_rejects_modification_of_append_only_employment_records()
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql("Host=unused;Database=unused;Username=unused;Password=unused")
            .Options;
        using var dbContext = new InternalSystemDbContext(
            options,
            [new FoundationEntityModelContributor(), new EmploymentEntityModelContributor()]);
        var history = new EmployeeStatusHistory(
            Guid.NewGuid(),
            Guid.NewGuid(),
            EmploymentStatus.PendingOnboarding,
            EmploymentStatus.Active,
            "identity linked",
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            Guid.NewGuid());

        dbContext.EmployeeStatusHistories.Attach(history);
        dbContext.Entry(history).State = EntityState.Modified;

        Assert.Throws<InvalidOperationException>(() => dbContext.SaveChanges());
    }
}
