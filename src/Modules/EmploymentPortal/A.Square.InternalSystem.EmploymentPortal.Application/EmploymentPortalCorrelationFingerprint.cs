using A.Square.InternalSystem.EmploymentPortal.Domain;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.EmploymentPortal.Application;

/// <summary>
/// Correlation idempotency fingerprint matching against employment change-set after-snapshots.
/// Empty fingerprint segments mean "not applicable" and are skipped (never treated as always-match).
/// </summary>
public static class EmploymentPortalCorrelationFingerprint
{
    public const int MaxActiveAdministrationHolders = 2;

    public sealed record SnapshotView(
        string? EmployeeNumber,
        string? DisplayName,
        string? WorkEmail,
        string? JobTitle,
        Guid? DepartmentId,
        IReadOnlyList<string> RoleCodes,
        IReadOnlyList<Guid> OrganizationalGroupIds);

    public static bool WouldExceedAdministrationCap(int currentActiveHolders, int additionalAssignments) =>
        currentActiveHolders + additionalAssignments > MaxActiveAdministrationHolders;

    /// <summary>
    /// Returns true when <paramref name="fingerprint"/> is null/empty (no fingerprint check)
    /// or when every applicable non-empty segment matches the after-snapshot for the operation.
    /// Committee revoke and CEO outgoing facets require additional live verification by the caller.
    /// </summary>
    public static bool MatchesAfterSnapshot(string operationType, string? fingerprint, SnapshotView after)
    {
        ArgumentNullException.ThrowIfNull(after);
        if (string.IsNullOrEmpty(fingerprint))
        {
            return true;
        }

        var segments = fingerprint.Split('|');
        return operationType switch
        {
            EmploymentPortalOperationTypes.Hire => MatchesHire(segments, after),
            EmploymentPortalOperationTypes.UpdateEmployee => MatchesPatch(segments, after),
            EmploymentPortalOperationTypes.Promote => MatchesPromote(segments, after),
            EmploymentPortalOperationTypes.Transfer => MatchesTransfer(segments, after),
            EmploymentPortalOperationTypes.AssignRole => MatchesAssignRole(segments, after),
            EmploymentPortalOperationTypes.RevokeRole => MatchesRevokeRole(segments, after),
            EmploymentPortalOperationTypes.Reactivate => MatchesReactivate(segments, after),
            EmploymentPortalOperationTypes.CommitteeChange => MatchesCommittee(segments, after),
            EmploymentPortalOperationTypes.CeoHandover => MatchesCeoHandoverIncoming(segments, after),
            EmploymentPortalOperationTypes.Activate or EmploymentPortalOperationTypes.Deactivate
                or EmploymentPortalOperationTypes.RevokeDepartment => true,
            _ => false,
        };
    }

    /// <summary>
    /// Committee revoke fingerprints need a live membership-ended check; assign is fully snapshot-covered.
    /// </summary>
    public static bool RequiresLiveCommitteeMembershipEndedCheck(string? fingerprint) =>
        !string.IsNullOrEmpty(fingerprint)
        && fingerprint.StartsWith("revoke|", StringComparison.Ordinal);

    public static bool TryParseCommitteeRevokeMembershipId(string? fingerprint, out Guid membershipId)
    {
        membershipId = Guid.Empty;
        if (!RequiresLiveCommitteeMembershipEndedCheck(fingerprint))
        {
            return false;
        }

        var segments = fingerprint!.Split('|');
        return segments.Length >= 2
            && !string.IsNullOrEmpty(segments[1])
            && Guid.TryParse(segments[1], out membershipId);
    }

    /// <summary>
    /// CEO handover fingerprints require live verification of the outgoing CEO (actor) facets.
    /// </summary>
    public static bool RequiresLiveOutgoingCeoFacetCheck(string operationType, string? fingerprint) =>
        string.Equals(operationType, EmploymentPortalOperationTypes.CeoHandover, StringComparison.Ordinal)
        && !string.IsNullOrEmpty(fingerprint);

    public static bool MatchesOutgoingCeoFacets(
        string? fingerprint,
        string? liveJobTitle,
        Guid? liveDepartmentId,
        IReadOnlyList<string> liveActiveRoleCodes)
    {
        if (string.IsNullOrEmpty(fingerprint))
        {
            return true;
        }

        var segments = fingerprint.Split('|');
        // incomingId|outgoingJobTitle|outgoingDeptOrEmpty|outgoingRolesCsv
        if (segments.Length < 2)
        {
            return false;
        }

        if (SegmentApplies(segments, 1)
            && !string.Equals(segments[1], liveJobTitle, StringComparison.Ordinal))
        {
            return false;
        }

        if (SegmentApplies(segments, 2))
        {
            if (!Guid.TryParse(segments[2], out var expectedDept)
                || liveDepartmentId != expectedDept)
            {
                return false;
            }
        }

        if (SegmentApplies(segments, 3))
        {
            var expected = ParseRoleCsv(segments[3]);
            var actual = new HashSet<string>(liveActiveRoleCodes, StringComparer.Ordinal);
            if (!expected.SetEquals(actual))
            {
                return false;
            }
        }

        return true;
    }

    public static string BuildHire(string employeeNumber, string normalizedEmailKey, string jobTitle) =>
        $"{employeeNumber}|{normalizedEmailKey}|{jobTitle}";

    public static string BuildPatch(string? displayName, string? workEmail) =>
        $"{displayName}|{workEmail}";

    public static string BuildPromote(string jobTitle) => jobTitle;

    public static string BuildTransfer(Guid departmentId) => departmentId.ToString("D");

    public static string BuildAssignRole(string roleCode, Guid? scopeDepartmentId) =>
        $"{roleCode}|{scopeDepartmentId}";

    public static string BuildRevokeRole(string roleCode) => roleCode;

    public static string BuildReactivate(string jobTitle, Guid? departmentId, IEnumerable<string> roleCodes) =>
        $"{jobTitle}|{departmentId}|{string.Join(',', roleCodes)}";

    public static string BuildCommitteeAssign(Guid organizationalGroupId) =>
        $"assign|{organizationalGroupId}";

    public static string BuildCommitteeRevoke(Guid membershipId) =>
        $"revoke|{membershipId}";

    public static string BuildCeoHandover(
        Guid incomingEmployeeId,
        string outgoingJobTitle,
        Guid? outgoingDepartmentId,
        IEnumerable<string> outgoingRoleCodes) =>
        $"{incomingEmployeeId}|{outgoingJobTitle}|{outgoingDepartmentId}|{string.Join(',', outgoingRoleCodes)}";

    private static bool MatchesHire(string[] segments, SnapshotView after)
    {
        if (SegmentApplies(segments, 0)
            && !string.Equals(segments[0], after.EmployeeNumber, StringComparison.Ordinal))
        {
            return false;
        }

        if (SegmentApplies(segments, 1))
        {
            var emailKey = after.WorkEmail is null
                ? null
                : EmploymentPortalFieldNormalization.NormalizeWorkEmailKey(after.WorkEmail);
            if (!string.Equals(segments[1], emailKey, StringComparison.Ordinal))
            {
                return false;
            }
        }

        if (SegmentApplies(segments, 2)
            && !string.Equals(segments[2], after.JobTitle, StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }

    private static bool MatchesPatch(string[] segments, SnapshotView after)
    {
        if (SegmentApplies(segments, 0)
            && !string.Equals(segments[0], after.DisplayName, StringComparison.Ordinal))
        {
            return false;
        }

        if (SegmentApplies(segments, 1)
            && !string.Equals(segments[1], after.WorkEmail, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private static bool MatchesPromote(string[] segments, SnapshotView after) =>
        !SegmentApplies(segments, 0)
        || string.Equals(segments[0], after.JobTitle, StringComparison.Ordinal);

    private static bool MatchesTransfer(string[] segments, SnapshotView after)
    {
        if (!SegmentApplies(segments, 0))
        {
            return true;
        }

        return Guid.TryParse(segments[0], out var departmentId)
            && after.DepartmentId == departmentId;
    }

    private static bool MatchesAssignRole(string[] segments, SnapshotView after)
    {
        if (!SegmentApplies(segments, 0))
        {
            return true;
        }

        return after.RoleCodes.Contains(segments[0], StringComparer.Ordinal);
    }

    private static bool MatchesRevokeRole(string[] segments, SnapshotView after)
    {
        if (!SegmentApplies(segments, 0))
        {
            return true;
        }

        return !after.RoleCodes.Contains(segments[0], StringComparer.Ordinal);
    }

    private static bool MatchesReactivate(string[] segments, SnapshotView after)
    {
        if (SegmentApplies(segments, 0)
            && !string.Equals(segments[0], after.JobTitle, StringComparison.Ordinal))
        {
            return false;
        }

        if (SegmentApplies(segments, 1))
        {
            if (!Guid.TryParse(segments[1], out var departmentId)
                || after.DepartmentId != departmentId)
            {
                return false;
            }
        }

        if (SegmentApplies(segments, 2))
        {
            var expected = ParseRoleCsv(segments[2]);
            var actual = new HashSet<string>(after.RoleCodes, StringComparer.Ordinal);
            if (!expected.SetEquals(actual))
            {
                return false;
            }
        }

        return true;
    }

    private static bool MatchesCommittee(string[] segments, SnapshotView after)
    {
        if (segments.Length < 1 || string.IsNullOrEmpty(segments[0]))
        {
            return false;
        }

        if (string.Equals(segments[0], "assign", StringComparison.Ordinal))
        {
            if (!SegmentApplies(segments, 1))
            {
                return true;
            }

            return Guid.TryParse(segments[1], out var groupId)
                && after.OrganizationalGroupIds.Contains(groupId);
        }

        if (string.Equals(segments[0], "revoke", StringComparison.Ordinal))
        {
            // Snapshot cannot prove membership ended; live check is required by the caller.
            return SegmentApplies(segments, 1);
        }

        return false;
    }

    private static bool MatchesCeoHandoverIncoming(string[] segments, SnapshotView after)
    {
        // incomingId is verified via change-set target; require CEO on after.role_codes.
        if (!after.RoleCodes.Contains(RoleCodes.CEO, StringComparer.Ordinal))
        {
            return false;
        }

        if (SegmentApplies(segments, 0)
            && (!Guid.TryParse(segments[0], out _) || segments[0].Length == 0))
        {
            return false;
        }

        return true;
    }

    private static bool SegmentApplies(string[] segments, int index) =>
        index < segments.Length && !string.IsNullOrEmpty(segments[index]);

    private static HashSet<string> ParseRoleCsv(string csv)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(csv))
        {
            return set;
        }

        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            set.Add(part);
        }

        return set;
    }
}
