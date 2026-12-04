using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Domain.Scheduling;

/// <summary>
///     Time window from <see cref="From" /> (inclusive) to <see cref="To" /> (exclusive).
///     Without <see cref="To" />, the window is open-ended: it applies from <see cref="From" /> onwards.
///     Two windows with the same bounds and value are equal.
/// </summary>
internal sealed record ScheduleWindow<T>
{
    public ScheduleWindow(UtcInstant from, UtcInstant? to, T value)
    {
        ArgumentNullException.ThrowIfNull(from);

        if (to is not null && to.Value <= from.Value)
        {
            throw new InvalidFeatureDefinitionException($"Schedule window 'From' ({from}) must be before 'To' ({to}).");
        }

        From = from;
        To = to;
        Value = value;
    }

    public UtcInstant From { get; }

    public UtcInstant? To { get; }

    public T Value { get; }

    public bool IsOpenEnded => To is null;

    public bool Contains(DateTimeOffset instant)
    {
        return instant >= From.Value && (To is null || instant < To.Value);
    }
}
