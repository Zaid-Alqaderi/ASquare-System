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
        error = string.Empty;

        var title = document.Title?.Trim() ?? string.Empty;
        var slug = document.Slug?.Trim().ToLowerInvariant() ?? string.Empty;
        var summary = document.Summary?.Trim() ?? string.Empty;
        var description = document.Description?.Trim() ?? string.Empty;
        var engagementType = document.EngagementType?.Trim().ToLowerInvariant() ?? string.Empty;

        if (document.DepartmentId == Guid.Empty)
        {
            error = "departmentId is required.";
            return false;
        }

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

        if (document.DisplayOrder < 0)
        {
            error = "displayOrder must be zero or greater.";
            return false;
        }

        var deadline = document.Deadline?.ToUniversalTime();
        if (deadline is not null && deadline <= now)
        {
            error = "deadline must be in the future.";
            return false;
        }

        var rawSkills = document.Skills ?? [];
        if (rawSkills.Count > MaxSkills)
        {
            error = $"skills may contain at most {MaxSkills} items.";
            return false;
        }

        var skills = new List<string>(rawSkills.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawSkill in rawSkills)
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

            skills.Add(skill);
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

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
