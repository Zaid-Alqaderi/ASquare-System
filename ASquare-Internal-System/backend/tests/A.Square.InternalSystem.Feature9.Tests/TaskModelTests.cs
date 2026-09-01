using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Tasks.Domain;
using A.Square.InternalSystem.Modules.Tasks.Infrastructure;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Feature9.Tests;

public sealed class TaskModelTests
{
    [Fact]
    public void Task_model_uses_canonical_tables_and_invariants()
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql("Host=unused;Database=unused;Username=unused;Password=unused")
            .Options;
        using var dbContext = new InternalSystemDbContext(
            options,
            [new FoundationEntityModelContributor(), new TaskEntityModelContributor()]);

        Assert.Equal("departments", dbContext.Model.FindEntityType(typeof(Department))?.GetTableName());
        Assert.Equal("employee_department_memberships", dbContext.Model.FindEntityType(typeof(EmployeeDepartmentMembership))?.GetTableName());
        Assert.Equal("tasks", dbContext.Model.FindEntityType(typeof(TaskItem))?.GetTableName());
        Assert.Equal("task_assignments", dbContext.Model.FindEntityType(typeof(TaskAssignment))?.GetTableName());
        Assert.Equal("task_assignment_status_history", dbContext.Model.FindEntityType(typeof(TaskAssignmentStatusHistory))?.GetTableName());

        var assignments = dbContext.Model.FindEntityType(typeof(TaskAssignment));
        Assert.Contains(assignments!.GetIndexes(), index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual([
                nameof(TaskAssignment.TaskId),
                nameof(TaskAssignment.AssigneeEmployeeId)]));

        var history = dbContext.Model.FindEntityType(typeof(TaskAssignmentStatusHistory));
        Assert.Contains(history!.GetIndexes(), index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual([
                nameof(TaskAssignmentStatusHistory.TaskAssignmentId),
                nameof(TaskAssignmentStatusHistory.OperationId)]));

        var roleAssignment = dbContext.Model.FindEntityType(typeof(EmployeeRoleAssignment));
        Assert.NotNull(roleAssignment?.FindProperty(nameof(EmployeeRoleAssignment.ScopeDepartmentId)));
    }

    [Fact]
    public void Task_status_history_is_application_append_only()
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql("Host=unused;Database=unused;Username=unused;Password=unused")
            .Options;
        using var dbContext = new InternalSystemDbContext(
            options,
            [new FoundationEntityModelContributor(), new TaskEntityModelContributor()]);
        var history = new TaskAssignmentStatusHistory(
            Guid.NewGuid(),
            Guid.NewGuid(),
            TaskAssignmentStatus.PendingAcceptance,
            TaskAssignmentStatus.Accepted,
            Guid.NewGuid(),
            null,
            Guid.NewGuid(),
            1,
            2,
            DateTimeOffset.UtcNow);

        dbContext.TaskAssignmentStatusHistories.Attach(history);
        dbContext.Entry(history).State = EntityState.Modified;

        Assert.Throws<InvalidOperationException>(() => dbContext.SaveChanges());
    }
}
