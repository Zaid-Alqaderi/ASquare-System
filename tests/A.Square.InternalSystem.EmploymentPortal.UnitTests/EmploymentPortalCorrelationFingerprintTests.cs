using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.EmploymentPortal.Domain;

namespace A.Square.InternalSystem.EmploymentPortal.UnitTests;

public sealed class EmploymentPortalCorrelationFingerprintTests
{
    [Fact]
    public void Hire_fingerprint_matches_snapshot_fields()
    {
        var after = new EmploymentPortalCorrelationFingerprint.SnapshotView(
            "EMP-1",
            "Name",
            "person@example.test",
            "Engineer",
            Guid.NewGuid(),
            ["Employee"],
            []);
        var fingerprint = EmploymentPortalCorrelationFingerprint.BuildHire(
            "EMP-1",
            EmploymentPortalFieldNormalization.NormalizeWorkEmailKey("person@example.test"),
            "Engineer");

        Assert.True(EmploymentPortalCorrelationFingerprint.MatchesAfterSnapshot(
            EmploymentPortalOperationTypes.Hire,
            fingerprint,
            after));
    }

    [Fact]
    public void Empty_fingerprint_segments_are_skipped_not_always_match()
    {
        var after = new EmploymentPortalCorrelationFingerprint.SnapshotView(
            "EMP-1",
            "Actual Name",
            "actual@example.test",
            "Title",
            null,
            ["Employee"],
            []);

        // Patch only work email; empty displayName segment must not force a match on display name.
        Assert.True(EmploymentPortalCorrelationFingerprint.MatchesAfterSnapshot(
            EmploymentPortalOperationTypes.UpdateEmployee,
            EmploymentPortalCorrelationFingerprint.BuildPatch(null, "actual@example.test"),
            after));

        Assert.False(EmploymentPortalCorrelationFingerprint.MatchesAfterSnapshot(
            EmploymentPortalOperationTypes.UpdateEmployee,
            EmploymentPortalCorrelationFingerprint.BuildPatch("Wrong Name", "actual@example.test"),
            after));
    }

    [Fact]
    public void Weak_substring_collision_does_not_match_hire()
    {
        // Old bug: Contains(firstSegment) would match employee_number substring collisions.
        var after = new EmploymentPortalCorrelationFingerprint.SnapshotView(
            "EMP-999",
            "Name",
            "other@example.test",
            "Engineer",
            null,
            ["Employee"],
            []);
        var fingerprint = EmploymentPortalCorrelationFingerprint.BuildHire(
            "EMP-9",
            EmploymentPortalFieldNormalization.NormalizeWorkEmailKey("person@example.test"),
            "Engineer");

        Assert.False(EmploymentPortalCorrelationFingerprint.MatchesAfterSnapshot(
            EmploymentPortalOperationTypes.Hire,
            fingerprint,
            after));
    }

    [Fact]
    public void Assign_and_revoke_role_fingerprints_use_role_codes()
    {
        var withHead = new EmploymentPortalCorrelationFingerprint.SnapshotView(
            null, null, null, null, null, ["Employee", "HeadOfDepartment"], []);
        var withoutHead = new EmploymentPortalCorrelationFingerprint.SnapshotView(
            null, null, null, null, null, ["Employee"], []);

        Assert.True(EmploymentPortalCorrelationFingerprint.MatchesAfterSnapshot(
            EmploymentPortalOperationTypes.AssignRole,
            EmploymentPortalCorrelationFingerprint.BuildAssignRole("HeadOfDepartment", Guid.NewGuid()),
            withHead));
        Assert.False(EmploymentPortalCorrelationFingerprint.MatchesAfterSnapshot(
            EmploymentPortalOperationTypes.AssignRole,
            EmploymentPortalCorrelationFingerprint.BuildAssignRole("HeadOfDepartment", Guid.NewGuid()),
            withoutHead));

        Assert.True(EmploymentPortalCorrelationFingerprint.MatchesAfterSnapshot(
            EmploymentPortalOperationTypes.RevokeRole,
            EmploymentPortalCorrelationFingerprint.BuildRevokeRole("HeadOfDepartment"),
            withoutHead));
        Assert.False(EmploymentPortalCorrelationFingerprint.MatchesAfterSnapshot(
            EmploymentPortalOperationTypes.RevokeRole,
            EmploymentPortalCorrelationFingerprint.BuildRevokeRole("HeadOfDepartment"),
            withHead));
    }

    [Fact]
    public void Ceo_handover_requires_ceo_on_after_and_matches_outgoing_facets()
    {
        var after = new EmploymentPortalCorrelationFingerprint.SnapshotView(
            null, null, null, "Kept Title", null, ["CEO"], []);
        var fingerprint = EmploymentPortalCorrelationFingerprint.BuildCeoHandover(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            "Advisor",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            ["Employee"]);

        Assert.True(EmploymentPortalCorrelationFingerprint.MatchesAfterSnapshot(
            EmploymentPortalOperationTypes.CeoHandover,
            fingerprint,
            after));

        Assert.True(EmploymentPortalCorrelationFingerprint.MatchesOutgoingCeoFacets(
            fingerprint,
            "Advisor",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            ["Employee"]));

        Assert.False(EmploymentPortalCorrelationFingerprint.MatchesOutgoingCeoFacets(
            fingerprint,
            "Wrong Title",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            ["Employee"]));
    }

    [Fact]
    public void Administration_cap_helper_rejects_third_holder()
    {
        Assert.False(EmploymentPortalCorrelationFingerprint.WouldExceedAdministrationCap(1, 1));
        Assert.True(EmploymentPortalCorrelationFingerprint.WouldExceedAdministrationCap(2, 1));
        Assert.Equal(2, EmploymentPortalCorrelationFingerprint.MaxActiveAdministrationHolders);
    }

    [Fact]
    public void Null_fingerprint_is_accepted_for_activate_style_operations()
    {
        var after = new EmploymentPortalCorrelationFingerprint.SnapshotView(
            null, null, null, null, null, ["Employee"], []);
        Assert.True(EmploymentPortalCorrelationFingerprint.MatchesAfterSnapshot(
            EmploymentPortalOperationTypes.Activate,
            null,
            after));
        Assert.True(EmploymentPortalCorrelationFingerprint.MatchesAfterSnapshot(
            EmploymentPortalOperationTypes.Deactivate,
            null,
            after));
    }
}
