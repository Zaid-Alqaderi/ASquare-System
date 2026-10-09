namespace A.Square.InternalSystem.Leave.Domain;

/// <summary>The three sequential review stages a leave request can be routed through. Not every request visits
/// every stage: routing starts above the submitter's own level (see <c>LeaveAuthorization.ResolveRequiredStages</c>).</summary>
public static class LeaveApprovalStages
{
    public const string Hod = "HOD";
    public const string Administration = "Administration";
    public const string Ceo = "CEO";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Hod,
        Administration,
        Ceo,
    };
}
