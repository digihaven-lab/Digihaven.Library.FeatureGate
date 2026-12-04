using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Domain.Settings;

/// <summary>Effective polling settings of a remote feature.</summary>
internal sealed record PollingSettings
{
    /// <summary>Default <see cref="Jitter" />: each wait is shortened by up to 10%.</summary>
    public const decimal DefaultJitter = 10m;

    /// <summary>Highest <see cref="Jitter" />, so that a feature is still refreshed regularly.</summary>
    public const decimal MaxJitter = 50m;

    public PollingSettings(bool enabled, TimeSpan interval, TimeSpan timeout, decimal jitter = DefaultJitter,
        TimeSpan? maxBackoff = null)
    {
        if (interval <= TimeSpan.Zero)
        {
            throw new InvalidFeatureDefinitionException(
                $"'Polling:Interval' must be greater than zero, got {interval}.");
        }

        if (timeout <= TimeSpan.Zero)
        {
            throw new InvalidFeatureDefinitionException($"'Polling:Timeout' must be greater than zero, got {timeout}.");
        }

        if (jitter is < 0 or > MaxJitter)
        {
            throw new InvalidFeatureDefinitionException(
                $"'Polling:Jitter' must be between 0 and {MaxJitter} (percent), got {jitter}.");
        }

        if (maxBackoff <= TimeSpan.Zero)
        {
            throw new InvalidFeatureDefinitionException(
                $"'Polling:MaxBackoff' must be greater than zero, got {maxBackoff}.");
        }

        Enabled = enabled;
        Interval = interval;
        Timeout = timeout;
        Jitter = jitter;
        MaxBackoff = maxBackoff ?? TimeSpan.FromMinutes(5);
    }

    public static PollingSettings Default { get; } = new(false, TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(10));

    public bool Enabled { get; }

    public TimeSpan Interval { get; }

    public TimeSpan Timeout { get; }

    /// <summary>
    ///     Percentage (0 to 50) by which each wait is randomly shortened, so that many instances don't poll the source at the
    ///     same moment. A wait is never longer than <see cref="Interval" />.
    /// </summary>
    public decimal Jitter { get; }

    /// <summary>
    ///     Longest wait after consecutive failures: the wait doubles at each failure (Interval × 2, × 4...) up to this value,
    ///     and never drops below <see cref="Interval" />. A success restores <see cref="Interval" />.
    /// </summary>
    public TimeSpan MaxBackoff { get; }

    /// <summary>
    ///     How long to wait before the next refresh after <paramref name="consecutiveFailures" /> failures in a row, shortened
    ///     by
    ///     <paramref name="roll" /> (in [0, 1)) times <see cref="Jitter" />%.
    /// </summary>
    public TimeSpan NextDelay(int consecutiveFailures, double roll)
    {
        var delay = Interval;
        if (consecutiveFailures > 0)
        {
            var cap = MaxBackoff > Interval ? MaxBackoff : Interval;
            var backoff = Interval.TotalMilliseconds * Math.Pow(2, Math.Min(consecutiveFailures, 30));
            delay = backoff >= cap.TotalMilliseconds ? cap : TimeSpan.FromMilliseconds(backoff);
        }

        return delay * (1 - (double)Jitter / 100 * roll);
    }

    /// <summary>Each property set in the override replaces the current one; unset properties are kept.</summary>
    public PollingSettings Apply(PollingOverride? overrides)
    {
        return overrides is null
            ? this
            : new PollingSettings(
                overrides.Enabled ?? Enabled,
                overrides.Interval ?? Interval,
                overrides.Timeout ?? Timeout,
                overrides.Jitter ?? Jitter,
                overrides.MaxBackoff ?? MaxBackoff);
    }
}
