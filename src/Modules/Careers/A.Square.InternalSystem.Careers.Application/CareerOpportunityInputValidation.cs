using System.Text.RegularExpressions;
using A.Square.InternalSystem.Careers.Domain;

namespace A.Square.InternalSystem.Careers.Application;

public sealed record NormalizedCareerOpportunityInput(
    Guid DepartmentId,
    string Title,
    string Slug,
    string Summary,
    string Description,
    string EngagementType,
    DateTimeOffset? Deadline,
    int DisplayOrder,
    IReadOnlyList<string> Skills);

public sealed record NormalizedCareerOpportunityUpdateInput(
    string Title,
    string Slug,
    string Summary,
    string Description,
    string EngagementType,
    DateTimeOffset? Deadline,
    int DisplayOrder,
    IReadOnlyList<string> Skills);

public static partial class CareerOpportunityInputValidation
{
    private const int MaxSkills = 50;

    public static bool TryNormalize(
        CreatePublishedCareerOpportunityDocument document,
        DateTimeOffset now,
        out NormalizedCareerOpportunityInput? normalized,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(document);
        normalized = null;

        if (document.DepartmentId == Guid.Empty)
        {
            error = "departmentId is required.";
            return false;
        }

        if (!TryNormalizeFields(
                document.Title,
                document.Slug,
                document.Summary,
                document.Description,
                document.EngagementType,
                document.DisplayOrder,
                document.Deadline,
                document.Skills,
                now,
                out var title,
                out var slug,
                out var summary,
                out var description,
                out var engagementType,
                out var deadline,
                out var skills,
                out error))
        {
            return false;
        }

        normalized = new NormalizedCareerOpportunityInput(
            document.DepartmentId,
            title,
            slug,
            summary,
            description,
            engagementType,
            deadline,
            document.DisplayOrder,
            skills);
        return true;
    }

    public static bool TryNormalizeUpdate(
        UpdatePublishedCareerOpportunityDocument document,
        DateTimeOffset now,
        out NormalizedCareerOpportunityUpdateInput? normalized,
        out string error)
    {
        ArgumentNullException.ThrowIfNull(document);
        normalized = null;

        if (!TryNormalizeFields(
                document.Title,
                document.Slug,
                document.Summary,
                document.Description,
                document.EngagementType,
                document.DisplayOrder,
                document.Deadline,
                document.Skills,
                now,
                out var title,
                out var slug,
                out var summary,
                out var description,
                out var engagementType,
                out var deadline,
                out var skills,
                out error))
        {
            return false;
        }

        normalized = new NormalizedCareerOpportunityUpdateInput(
            title,
            slug,
            summary,
            description,
            engagementType,
            deadline,
            document.DisplayOrder,
            skills);
        return true;
    }

    private static bool TryNormalizeFields(
        string? rawTitle,
        string? rawSlug,
        string? rawSummary,
        string? rawDescription,
        string? rawEngagementType,
        int displayOrder,
        DateTimeOffset? rawDeadline,
        IReadOnlyList<string>? rawSkills,
        DateTimeOffset now,
        out string title,
        out string slug,
        out string summary,
        out string description,
        out string engagementType,
        out DateTimeOffset? deadline,
        out List<string> skills,
        out string error)
    {
        title = rawTitle?.Trim() ?? string.Empty;
        slug = rawSlug?.Trim().ToLowerInvariant() ?? string.Empty;
        summary = rawSummary?.Trim() ?? string.Empty;
        description = rawDescription?.Trim() ?? string.Empty;
        engagementType = rawEngagementType?.Trim().ToLowerInvariant() ?? string.Empty;
        deadline = null;
        skills = [];
        error = string.Empty;

        if (title.Length is < 1 or > 160)
        {
            error = "title must contain between 1 and 160 characters.";
            return false;
        }

        if (slug.Length is < 1 or > 100 || !SlugPattern().IsMatch(slug))
        {
            error = "slug must be a lowercase kebab-case value of at most 100 characters.";
            return false;
        }

        if (summary.Length is < 1 or > 500)
        {
            error = "summary must contain between 1 and 500 characters.";
            return false;
        }

        if (description.Length == 0)
        {
            error = "description is required.";
            return false;
        }

        if (!EngagementTypes.IsAllowed(engagementType))
        {
            error = "engagementType must be internship, full-time, part-time or contract.";
            return false;
        }

        if (displayOrder < 0)
        {
            error = "displayOrder must be zero or greater.";
            return false;
        }

        deadline = rawDeadline?.ToUniversalTime();
        if (deadline is not null && deadline <= now)
        {
            error = "deadline must be in the future.";
            return false;
        }

        var skillValues = rawSkills ?? [];
        if (skillValues.Count > MaxSkills)
        {
            error = $"skills may contain at most {MaxSkills} items.";
            return false;
        }

        var normalizedSkills = new List<string>(skillValues.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawSkill in skillValues)
        {
            var skill = rawSkill?.Trim() ?? string.Empty;
            if (skill.Length is < 1 or > 120)
            {
                error = "each skill must contain between 1 and 120 characters.";
                return false;
            }

            if (!seen.Add(skill))
            {
                error = "skills cannot contain duplicates.";
                return false;
            }

            normalizedSkills.Add(skill);
        }

        skills = normalizedSkills;
        return true;
    }

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
