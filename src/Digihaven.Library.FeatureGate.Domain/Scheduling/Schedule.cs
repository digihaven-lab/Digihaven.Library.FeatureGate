using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Domain.Scheduling;

/// <summary>
///     Ordered, non-overlapping UTC windows with a mandatory default.
///     The default applies before the first window, in gaps, and after a last window that has an end.
///     Only the last window may be open-ended. Two schedules with the same default and windows are equal.
/// </summary>
internal sealed record Schedule<T>
{
    private readonly ScheduleWindow<T>[] _windows;

    public Schedule(T defaultValue, IEnumerable<ScheduleWindow<T>> windows)
    {
        ArgumentNullException.ThrowIfNull(windows);

        var ordered = windows.OrderBy(w => w.From.Value).ToArray();

        for (var i = 0; i < ordered.Length - 1; i++)
        {
            var current = ordered[i];
            var next = ordered[i + 1];

            if (current.To is null)
            {
                throw new InvalidFeatureDefinitionException(
                    $"Only the last schedule window may omit 'To'; the window starting at {current.From} is followed by another window.");
            }

            if (current.To.Value > next.From.Value)
            {
                throw new InvalidFeatureDefinitionException(
                    $"Schedule windows overlap: [{current.From}, {current.To}) and the window starting at {next.From}.");
            }
        }

        Default = defaultValue;
        _windows = ordered;
    }

    public T Default { get; }

    public IReadOnlyList<ScheduleWindow<T>> Windows => _windows;

    public bool Equals(Schedule<T>? other)
    {
        return other is not null
               && EqualityComparer<T>.Default.Equals(Default, other.Default)
               && _windows.SequenceEqual(other._windows);
    }

    public T Resolve(DateTimeOffset instant)
    {
        foreach (var window in _windows)
        {
            if (window.Contains(instant))
            {
                return window.Value;
            }
        }

        return Default;
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Default);
        foreach (var window in _windows)
        {
            hash.Add(window);
        }

        return hash.ToHashCode();
    }
}
