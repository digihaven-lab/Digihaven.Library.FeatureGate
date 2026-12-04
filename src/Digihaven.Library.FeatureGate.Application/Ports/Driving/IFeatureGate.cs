namespace Digihaven.Library.FeatureGate.Application.Ports.Driving;

/// <summary>
///     Reads the features declared under <c>FeatureGate:Features</c>. Registered as a singleton.
///     Names are case-insensitive. Reading a feature with a method that does not match its type,
///     or reading an undeclared feature, throws <see cref="Domain.Exceptions.FeatureGateException" />.
/// </summary>
public interface IFeatureGate
{
    /// <summary>Names of every declared feature.</summary>
    IReadOnlyCollection<string> Features { get; }

    /// <summary>Reads a <c>Boolean</c> or <c>Percentage</c> feature. Percentage rolls again on every call.</summary>
    /// <exception cref="Domain.Exceptions.FeatureGateException">
    ///     The feature is a <c>StickyPercentage</c>: use the overload
    ///     with a key.
    /// </exception>
    bool IsEnabled(string name);

    /// <summary>
    ///     Reads a <c>Boolean</c>, <c>Percentage</c> or <c>StickyPercentage</c> feature for <paramref name="key" /> (a user
    ///     id, a
    ///     tenant...). A <c>StickyPercentage</c> always gives the same answer for the same key; the other types ignore the
    ///     key.
    /// </summary>
    bool IsEnabled(string name, string key);

    /// <summary>
    ///     Reads a <c>Selector</c>, <c>Ranged</c> (1-based bucket, rolled on every call)
    ///     or <c>ScheduledSelector</c> feature.
    /// </summary>
    /// <exception cref="Domain.Exceptions.FeatureGateException">
    ///     The feature is a <c>StickyRanged</c>: use the overload with a
    ///     key.
    /// </exception>
    int GetSelector(string name);

    /// <summary>
    ///     Reads a <c>Selector</c>, <c>Ranged</c>, <c>StickyRanged</c> or <c>ScheduledSelector</c> feature for
    ///     <paramref name="key" />
    ///     (a user id, a tenant...). A <c>StickyRanged</c> always gives the same bucket for the same key; the other types
    ///     ignore the key.
    /// </summary>
    int GetSelector(string name, string key);

    /// <summary>Reads a <c>StringSelector</c> or <c>ScheduledStringSelector</c> feature.</summary>
    string GetStringSelector(string name);

    /// <summary>The feature's <c>Description</c>, or null when none is declared.</summary>
    string? GetDescription(string name);

    /// <summary>
    ///     Why the feature returns what it returns right now: declaration, value source (appsettings, remote, last known good,
    ///     expired) and remote refresh status.
    /// </summary>
    FeatureDetails GetDetails(string name);

    /// <summary>
    ///     Raised after one or more features changed: a hot reload, a remote value applied or dropped, an expiry. It runs on
    ///     the
    ///     thread that made the change (the reload or polling thread, or a reader for an expiry); a handler that throws is
    ///     logged
    ///     and doesn't stop the others. Handlers should be quick: read the new values with the usual methods.
    /// </summary>
    event EventHandler<FeatureGateChangedEventArgs>? Changed;
}
