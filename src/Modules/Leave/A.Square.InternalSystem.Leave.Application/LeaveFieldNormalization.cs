namespace A.Square.InternalSystem.Leave.Application;

public static class LeaveFieldNormalization
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int MaxReasonLength = 2000;

    public static bool TryGetSkipOffset(int page, int pageSize, out int skip, out string error)
    {
        skip = 0;
        error = string.Empty;
        if (page < 1)
        {
            error = "page must be at least 1.";
            return false;
        }

        if (pageSize < 1 || pageSize > MaxPageSize)
        {
            error = $"pageSize must be between 1 and {MaxPageSize}.";
            return false;
        }

        skip = (page - 1) * pageSize;
        return true;
    }
}
