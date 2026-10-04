namespace A.Square.InternalSystem.Calendar.Application;

/// <summary>
/// Pre-query list bounds from D-009. Offset and exclusive <c>to</c> arithmetic are checked
/// so overflow cannot escape as a 500 from the query pipeline.
/// </summary>
public static class CalendarListQueryConstraints
{
    public static bool TryGetSkipOffset(int page, int pageSize, out int offset, out string error)
    {
        offset = 0;
        error = string.Empty;

        if (page < 1)
        {
            error = "page must be >= 1.";
            return false;
        }

        if (pageSize is < 1 or > 100)
        {
            error = "pageSize must be between 1 and 100.";
            return false;
        }

        try
        {
            offset = checked((page - 1) * pageSize);
            return true;
        }
        catch (OverflowException)
        {
            error = "page and pageSize combination exceeds the supported offset range.";
            return false;
        }
    }

    public static bool TryGetExclusiveUpperBound(DateOnly inclusiveTo, out DateOnly exclusiveTo, out string error)
    {
        exclusiveTo = default;
        error = string.Empty;
        try
        {
            exclusiveTo = inclusiveTo.AddDays(1);
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            error = "to is out of the supported date range.";
            return false;
        }
    }
}
