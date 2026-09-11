namespace A.Square.InternalSystem.Identity.Application;

public sealed record IdentityError(string Code, string Message);

public sealed class IdentityResult
{
    private IdentityResult(bool succeeded, IdentityError? error)
    {
        Succeeded = succeeded;
        Error = error;
    }

    public bool Succeeded { get; }
    public IdentityError? Error { get; }

    public static IdentityResult Success() => new(true, null);

    public static IdentityResult Failure(string code, string message) =>
        new(false, new IdentityError(code, message));
}

public sealed class IdentityResult<T>
{
    private IdentityResult(bool succeeded, T? value, IdentityError? error)
    {
        Succeeded = succeeded;
        Value = value;
        Error = error;
    }

    public bool Succeeded { get; }
    public T? Value { get; }
    public IdentityError? Error { get; }

    public static IdentityResult<T> Success(T value) => new(true, value, null);

    public static IdentityResult<T> Failure(string code, string message) =>
        new(false, default, new IdentityError(code, message));
}
