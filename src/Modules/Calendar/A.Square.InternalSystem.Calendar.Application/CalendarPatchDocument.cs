namespace A.Square.InternalSystem.Calendar.Application;

public enum OptionalPatchValueKind
{
    Omitted,
    Null,
    Present,
}

public readonly struct OptionalPatchString
{
    private OptionalPatchString(OptionalPatchValueKind kind, string? value)
    {
        Kind = kind;
        Value = value;
    }

    public OptionalPatchValueKind Kind { get; }
    public string? Value { get; }
    public bool IsPresent => Kind is not OptionalPatchValueKind.Omitted;

    public static OptionalPatchString Omitted { get; } = new(OptionalPatchValueKind.Omitted, null);
    public static OptionalPatchString FromNull() => new(OptionalPatchValueKind.Null, null);
    public static OptionalPatchString FromString(string value) => new(OptionalPatchValueKind.Present, value);
}

public readonly struct OptionalPatchBool
{
    private OptionalPatchBool(OptionalPatchValueKind kind, bool value)
    {
        Kind = kind;
        Value = value;
    }

    public OptionalPatchValueKind Kind { get; }
    public bool Value { get; }
    public bool IsPresent => Kind is OptionalPatchValueKind.Present;

    public static OptionalPatchBool Omitted { get; } = new(OptionalPatchValueKind.Omitted, false);
    public static OptionalPatchBool FromValue(bool value) => new(OptionalPatchValueKind.Present, value);
}

public readonly struct OptionalPatchDateOnly
{
    private OptionalPatchDateOnly(OptionalPatchValueKind kind, DateOnly? value)
    {
        Kind = kind;
        Value = value;
    }

    public OptionalPatchValueKind Kind { get; }
    public DateOnly? Value { get; }
    public bool IsPresent => Kind is not OptionalPatchValueKind.Omitted;

    public static OptionalPatchDateOnly Omitted { get; } = new(OptionalPatchValueKind.Omitted, null);
    public static OptionalPatchDateOnly FromNull() => new(OptionalPatchValueKind.Null, null);
    public static OptionalPatchDateOnly FromValue(DateOnly value) => new(OptionalPatchValueKind.Present, value);
}

public readonly struct OptionalPatchInstant
{
    private OptionalPatchInstant(OptionalPatchValueKind kind, DateTimeOffset? value)
    {
        Kind = kind;
        Value = value;
    }

    public OptionalPatchValueKind Kind { get; }
    public DateTimeOffset? Value { get; }
    public bool IsPresent => Kind is not OptionalPatchValueKind.Omitted;

    public static OptionalPatchInstant Omitted { get; } = new(OptionalPatchValueKind.Omitted, null);
    public static OptionalPatchInstant FromNull() => new(OptionalPatchValueKind.Null, null);
    public static OptionalPatchInstant FromValue(DateTimeOffset value) => new(OptionalPatchValueKind.Present, value);
}

public sealed class CalendarPatchDocument
{
    public required Guid RowVersion { get; init; }
    public OptionalPatchString Title { get; init; } = OptionalPatchString.Omitted;
    public OptionalPatchString Description { get; init; } = OptionalPatchString.Omitted;
    public OptionalPatchString ClientNameSnapshot { get; init; } = OptionalPatchString.Omitted;
    public OptionalPatchBool IsAllDay { get; init; } = OptionalPatchBool.Omitted;
    public OptionalPatchDateOnly StartDate { get; init; } = OptionalPatchDateOnly.Omitted;
    public OptionalPatchDateOnly EndDate { get; init; } = OptionalPatchDateOnly.Omitted;
    public OptionalPatchInstant StartsAt { get; init; } = OptionalPatchInstant.Omitted;
    public OptionalPatchInstant EndsAt { get; init; } = OptionalPatchInstant.Omitted;
    public OptionalPatchString TimeZoneId { get; init; } = OptionalPatchString.Omitted;
    public OptionalPatchString LocationType { get; init; } = OptionalPatchString.Omitted;
    public OptionalPatchString LocationText { get; init; } = OptionalPatchString.Omitted;
    public OptionalPatchString OnlineMeetingUrl { get; init; } = OptionalPatchString.Omitted;

    public bool HasAnyMutableProperty =>
        Title.IsPresent ||
        Description.IsPresent ||
        ClientNameSnapshot.IsPresent ||
        IsAllDay.IsPresent ||
        StartDate.IsPresent ||
        EndDate.IsPresent ||
        StartsAt.IsPresent ||
        EndsAt.IsPresent ||
        TimeZoneId.IsPresent ||
        LocationType.IsPresent ||
        LocationText.IsPresent ||
        OnlineMeetingUrl.IsPresent;
}
