using A.Square.InternalSystem.Modules.Tasks.Domain;

namespace A.Square.InternalSystem.Modules.Tasks.Application;

public sealed class TaskValidator
{
    private readonly TaskPolicy _policy;

    public TaskValidator(TaskPolicy policy)
    {
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
        if (_policy.MaxTitleLength <= 0
            || _policy.MaxDescriptionLength <= 0
            || _policy.MaxTimeZoneIdLength <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(policy), "Task input limits must be positive.");
        }
    }

    public TaskDraft Validate(
        string title,
        string description,
        TaskPriority priority,
        DateTimeOffset deadlineAt,
        string timeZoneId)
    {
        var normalizedTitle = NormalizeText(title, _policy.MaxTitleLength, "title");
        var normalizedDescription = NormalizeText(description, _policy.MaxDescriptionLength, "description");
        var normalizedTimeZoneId = NormalizeText(timeZoneId, _policy.MaxTimeZoneIdLength, "time zone identifier");
        if (!Enum.IsDefined(priority))
        {
            throw new TaskValidationException("The task priority is invalid.");
        }

        return new TaskDraft(
            normalizedTitle,
            normalizedDescription,
            priority,
            deadlineAt.ToUniversalTime(),
            normalizedTimeZoneId);
    }

    public string ValidateRejectionReason(string reason) =>
        NormalizeText(reason, _policy.MaxDescriptionLength, "rejection reason");

    private static string NormalizeText(string value, int maxLength, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new TaskValidationException($"The {label} is required.");
        }

        var normalized = value.Trim();
        if (normalized.Length > maxLength || normalized.Any(char.IsControl))
        {
            throw new TaskValidationException($"The {label} is invalid.");
        }

        return normalized;
    }
}
