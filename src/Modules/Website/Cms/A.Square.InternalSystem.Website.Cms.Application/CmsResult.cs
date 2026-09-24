namespace A.Square.InternalSystem.Website.Cms.Application;

public sealed record CmsResult<T>
{
    private CmsResult(bool succeeded, T? value, string? errorCode, string? errorDetail, object? conflict)
    {
        Succeeded = succeeded;
        Value = value;
        ErrorCode = errorCode;
        ErrorDetail = errorDetail;
        Conflict = conflict;
    }

    public bool Succeeded { get; }

    public T? Value { get; }

    public string? ErrorCode { get; }

    public string? ErrorDetail { get; }

    public object? Conflict { get; }

    public static CmsResult<T> Success(T value) => new(true, value, null, null, null);

    public static CmsResult<T> Failure(string errorCode, string detail, object? conflict = null) =>
        new(false, default, errorCode, detail, conflict);
}

public sealed record CmsResult
{
    private CmsResult(bool succeeded, string? errorCode, string? errorDetail, object? conflict)
    {
        Succeeded = succeeded;
        ErrorCode = errorCode;
        ErrorDetail = errorDetail;
        Conflict = conflict;
    }

    public bool Succeeded { get; }

    public string? ErrorCode { get; }

    public string? ErrorDetail { get; }

    public object? Conflict { get; }

    public static CmsResult Success() => new(true, null, null, null);

    public static CmsResult Failure(string errorCode, string detail, object? conflict = null) =>
        new(false, errorCode, detail, conflict);
}
