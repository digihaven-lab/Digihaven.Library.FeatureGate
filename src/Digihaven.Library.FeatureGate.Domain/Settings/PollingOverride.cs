namespace Digihaven.Library.FeatureGate.Domain.Settings;

/// <summary>Polling properties set at one level (global or feature). Null means "not set here".</summary>
internal sealed class PollingOverride
{
    public PollingOverride(bool? enabled, TimeSpan? interval, TimeSpan? timeout, decimal? jitter = null,
        TimeSpan? maxBackoff = null)
    {
        Enabled = enabled;
        Interval = interval;
        Timeout = timeout;
        Jitter = jitter;
        MaxBackoff = maxBackoff;
    }

    public bool? Enabled { get; }

    public TimeSpan? Interval { get; }

    public TimeSpan? Timeout { get; }

    public decimal? Jitter { get; }

    public TimeSpan? MaxBackoff { get; }
}
