namespace Digihaven.Library.FeatureGate.Domain.Features;

/// <summary>The kind of a feature, declared with the <c>Type</c> key in appsettings.</summary>
public enum FeatureType
{
    /// <summary>Fixed on/off value.</summary>
    Boolean,

    /// <summary>Enabled for N% of calls, picked at random on every call.</summary>
    Percentage,

    /// <summary>Weighted buckets summing to 100; returns the 1-based bucket picked at random on every call.</summary>
    Ranged,

    /// <summary>Fixed integer.</summary>
    Selector,

    /// <summary>Fixed string.</summary>
    StringSelector,

    /// <summary>Integer chosen by UTC time windows, with a mandatory default.</summary>
    ScheduledSelector,

    /// <summary>String chosen by UTC time windows, with a mandatory default.</summary>
    ScheduledStringSelector,

    /// <summary>Enabled for N% of keys (a user, a tenant...): the same key always gets the same answer.</summary>
    StickyPercentage,

    /// <summary>Weighted buckets summing to 100; the same key always gets the same 1-based bucket.</summary>
    StickyRanged
}
