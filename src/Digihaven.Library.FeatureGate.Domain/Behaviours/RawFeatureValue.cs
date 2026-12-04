namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>
///     Source-neutral, untyped shape of a feature value, as read by an adapter (appsettings or remote JSON).
///     <see cref="BehaviourFactory" /> turns it into a validated behaviour.
/// </summary>
internal sealed class RawFeatureValue
{
    public RawFeatureValue(
        string? value,
        IReadOnlyList<string?>? values,
        string? defaultValue,
        IReadOnlyList<RawScheduleWindow>? schedule)
    {
        Value = value;
        Values = values is null ? null : [.. values];
        Default = defaultValue;
        Schedule = schedule is null ? null : [.. schedule];
    }

    public string? Value { get; }

    public IReadOnlyList<string?>? Values { get; }

    public string? Default { get; }

    public IReadOnlyList<RawScheduleWindow>? Schedule { get; }

    public static RawFeatureValue Scalar(string? value)
    {
        return new RawFeatureValue(value, null, null, null);
    }

    public static RawFeatureValue List(IReadOnlyList<string?> values)
    {
        return new RawFeatureValue(null, values, null, null);
    }

    public static RawFeatureValue Scheduled(string? defaultValue, IReadOnlyList<RawScheduleWindow>? schedule)
    {
        return new RawFeatureValue(null, null, defaultValue, schedule);
    }
}
