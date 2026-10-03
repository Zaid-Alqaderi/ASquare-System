using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Reports.Application;
using A.Square.InternalSystem.Reports.Domain;

namespace A.Square.InternalSystem.Reports.UnitTests;

public sealed class ReportsRulesAndLifecycleTests
{
    [Fact]
    public void Content_is_trimmed_and_empty_or_oversized_values_are_rejected()
    {
        Assert.True(ReportsRules.TryNormalizeContent("  Title\r\n", "\tBody  ", out var title, out var body, out _));
        Assert.Equal("Title", title);
        Assert.Equal("Body", body);
        Assert.False(ReportsRules.TryNormalizeContent(" ", "Body", out _, out _, out _));
        Assert.False(ReportsRules.TryNormalizeContent("Title", new string('x', ReportsRules.BodyMax + 1), out _, out _, out _));
    }

    [Fact]
    public void Authority_helpers_honor_scope_and_allow_active_ceo_submission()
    {
        var department = Guid.NewGuid();
        var head = Context(department, new ActiveRoleGrant("HeadOfDepartment", department));
        var wrongScope = Context(department, new ActiveRoleGrant("HeadOfDepartment", Guid.NewGuid()));
        var committee = Context(null, groups: [new ActiveOrganizationalGroup(Guid.NewGuid(), "ADMINISTRATION_COMMITTEE")]);
        var ceo = Context(null, new ActiveRoleGrant("CEO", null));
        Assert.True(ReportsRules.IsHead(head));
        Assert.False(ReportsRules.IsHead(wrongScope));
        Assert.True(ReportsRules.IsCommitteeMember(committee));
        Assert.True(ReportsRules.CanSubmit(ceo));
    }

    [Fact]
    public void Aggregate_retains_submission_count_and_enforces_editable_states()
    {
        var now = DateTimeOffset.UtcNow;
        var report = new Report(Guid.NewGuid(), Guid.NewGuid(), "Title", "Body", now, Guid.NewGuid());
        Assert.Equal(1, report.Submit(now.AddMinutes(1)));
        Assert.Throws<InvalidOperationException>(() => report.Edit("Changed", "Changed", now.AddMinutes(2)));
        Assert.Equal(2, report.AdvanceCascade(now.AddMinutes(2)));
        report.MarkReturned(now.AddMinutes(2));
        report.Edit("Changed", "Changed", now.AddMinutes(3));
        Assert.Equal(3, report.Submit(now.AddMinutes(4)));
        report.MarkApproved(now.AddMinutes(5));
        Assert.Equal(ReportStatuses.Approved, report.Status);
    }

    private static CurrentEmployeeAuthorizationContext Context(Guid? department, ActiveRoleGrant? role = null, ImmutableArray<ActiveOrganizationalGroup> groups = default) =>
        new(Guid.NewGuid(), "Active", department, role is null ? [] : [role], groups.IsDefault ? [] : groups);
}
