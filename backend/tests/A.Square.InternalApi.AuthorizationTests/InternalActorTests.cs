namespace A.Square.InternalApi.AuthorizationTests;

using A.Square.InternalApi.Authorization;

public sealed class InternalActorTests
{
    private static readonly Guid TenantId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    private static readonly Guid ObjectId = Guid.Parse("20000000-0000-0000-0000-000000000001");
    private static readonly Guid DepartmentId = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private static readonly Guid OtherDepartmentId = Guid.Parse("30000000-0000-0000-0000-000000000002");
    private static readonly Guid GroupId = Guid.Parse("40000000-0000-0000-0000-000000000001");

    [Fact]
    public void Valid_actor_preserves_exact_workflow_tuples_without_cartesian_expansion()
    {
        var scope = new WorkflowCapabilityScope(
            WorkflowApplicationRole.CareerReviewer,
            DepartmentId,
            GroupId);

        var valid = InternalActor.TryCreate(
            TenantId,
            ObjectId,
            "Test actor",
            BusinessRole.Head,
            [DepartmentId, OtherDepartmentId],
            [scope],
            out var actor,
            true);

        Assert.True(valid);
        var typedActor = Assert.IsType<InternalActor>(actor);
        var actual = Assert.Single(typedActor.WorkflowScopes);
        Assert.Equal(scope, actual);
        Assert.True(typedActor.IsAdministrationCommitteeMember);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Empty_trusted_identifiers_fail_closed(
        bool emptyTenant,
        bool emptyObject,
        bool emptyDepartment)
    {
        var valid = InternalActor.TryCreate(
            emptyTenant ? Guid.Empty : TenantId,
            emptyObject ? Guid.Empty : ObjectId,
            null,
            BusinessRole.Employee,
            [emptyDepartment ? Guid.Empty : DepartmentId],
            [],
            out var actor);

        Assert.False(valid);
        Assert.Null(actor);
    }

    [Fact]
    public void Malformed_display_snapshot_fails_closed()
    {
        var valid = InternalActor.TryCreate(
            TenantId,
            ObjectId,
            "unsafe\nname",
            BusinessRole.Employee,
            [],
            [],
            out var actor);

        Assert.False(valid);
        Assert.Null(actor);
    }

    [Theory]
    [InlineData("")]
    [InlineData("unsafe\nname")]
    public void Invalid_staff_directory_entries_fail_closed(string displayName)
    {
        var valid = StaffDirectoryEntry.TryCreate(
            TenantId,
            ObjectId,
            displayName,
            BusinessRole.Employee,
            [DepartmentId],
            out var entry);

        Assert.False(valid);
        Assert.Null(entry);
    }
}
