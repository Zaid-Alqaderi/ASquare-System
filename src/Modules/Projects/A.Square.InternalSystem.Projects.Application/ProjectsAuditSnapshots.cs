namespace A.Square.InternalSystem.Projects.Application;

public static class ProjectsAuditSnapshots
{
    /// <summary>Field codes <see cref="ProjectsAuditCodes.ProjectRenamed"/>'s after-snapshot may name in
    /// <c>changed_fields</c>. Only "name" exists today; the snapshot never carries the actual before/after text
    /// (free-text fields are never written to Shared Audit — same rule as every other module's Updated action).
    /// Also reused as-is by <see cref="ProjectsAuditCodes.ProjectBoardColumnAdded"/> (a column's initial name) and
    /// <see cref="ProjectsAuditCodes.ProjectBoardColumnRenamed"/> (a column's changed name) — same rule, same one
    /// possible field.</summary>
    public static readonly string[] ChangedFieldCodes = ["name"];
}
