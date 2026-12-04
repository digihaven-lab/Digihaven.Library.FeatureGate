using System.Collections.Concurrent;
using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Testing;

/// <summary>
///     An <see cref="IFeatureGate" /> for tests, set up in code: no configuration, no host, no remote source.
///     It behaves like the real gate where tests rely on it: names are case-insensitive, reading an undeclared feature or
///     using
///     the wrong method throws <see cref="FeatureGateException" />, sticky features need a key, and every change raises
///     <see cref="Changed" />. It is thread-safe.
/// </summary>
/// <example>
///     <code>
/// var gate = new InMemoryFeatureGate()
///     .WithBoolean("NewCheckout", true)
///     .WithSelector("ApiVersion", 2)
///     .WithSticky("NewSearch", userId => userId == "alice");
/// gate.WithBoolean("NewCheckout", false); // later in the test: raises Changed
/// </code>
/// </example>
public sealed class InMemoryFeatureGate : IFeatureGate
{
    private readonly ConcurrentDictionary<string, Entry> _features = new(StringComparer.OrdinalIgnoreCase);

    /// <inheritdoc />
    public event EventHandler<FeatureGateChangedEventArgs>? Changed;

    /// <inheritdoc />
    public IReadOnlyCollection<string> Features => [.. _features.Values.Select(e => e.Name)];

    /// <inheritdoc />
    public bool IsEnabled(string name)
    {
        return ReadBoolean(name, null);
    }

    /// <inheritdoc />
    public bool IsEnabled(string name, string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return ReadBoolean(name, key);
    }

    /// <inheritdoc />
    public int GetSelector(string name)
    {
        return ReadInteger(name, null);
    }

    /// <inheritdoc />
    public int GetSelector(string name, string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return ReadInteger(name, key);
    }

    /// <inheritdoc />
    public string GetStringSelector(string name)
    {
        var entry = Find(name);
        return entry.Value as string ?? throw WrongMethod(entry, nameof(GetStringSelector));
    }

    /// <inheritdoc />
    public string? GetDescription(string name)
    {
        return Find(name).Description;
    }

    /// <inheritdoc />
    public FeatureDetails GetDetails(string name)
    {
        var entry = Find(name);
        return new FeatureDetails(entry.Name, entry.Type, FeatureValueSource.Appsettings, entry.Description,
            entry.Owner);
    }

    /// <summary>Declares (or replaces) a <c>Boolean</c> feature.</summary>
    public InMemoryFeatureGate WithBoolean(string name, bool value, string? description = null, string? owner = null)
    {
        return Set(name, FeatureType.Boolean, value, description, owner);
    }

    /// <summary>Declares (or replaces) a <c>Selector</c> feature.</summary>
    public InMemoryFeatureGate WithSelector(string name, int value, string? description = null, string? owner = null)
    {
        return Set(name, FeatureType.Selector, value, description, owner);
    }

    /// <summary>Declares (or replaces) a <c>StringSelector</c> feature.</summary>
    public InMemoryFeatureGate WithString(string name, string value, string? description = null, string? owner = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Set(name, FeatureType.StringSelector, value, description, owner);
    }

    /// <summary>Declares (or replaces) a <c>StickyPercentage</c> feature, answering per key with <paramref name="byKey" />.</summary>
    public InMemoryFeatureGate WithSticky(string name, Func<string, bool> byKey, string? description = null,
        string? owner = null)
    {
        ArgumentNullException.ThrowIfNull(byKey);
        return Set(name, FeatureType.StickyPercentage, byKey, description, owner);
    }

    /// <summary>
    ///     Declares (or replaces) a <c>StickyRanged</c> feature, answering a bucket per key with
    ///     <paramref name="byKey" />.
    /// </summary>
    public InMemoryFeatureGate WithStickySelector(string name, Func<string, int> byKey, string? description = null,
        string? owner = null)
    {
        ArgumentNullException.ThrowIfNull(byKey);
        return Set(name, FeatureType.StickyRanged, byKey, description, owner);
    }

    /// <summary>Removes a feature (raises <see cref="Changed" /> if it existed).</summary>
    public InMemoryFeatureGate Remove(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (_features.TryRemove(name.Trim(), out var removed))
        {
            RaiseChanged(removed.Name);
        }

        return this;
    }

    private InMemoryFeatureGate Set(string name, FeatureType type, object value, string? description, string? owner)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var trimmed = name.Trim();
        _features[trimmed] = new Entry(trimmed, type, value, description, owner);
        RaiseChanged(trimmed);
        return this;
    }

    private bool ReadBoolean(string name, string? key)
    {
        var entry = Find(name);
        return entry.Value switch
        {
            bool value => value,
            Func<string, bool> byKey => byKey(key ?? throw KeyRequired(entry, nameof(IsEnabled))),
            _ => throw WrongMethod(entry, nameof(IsEnabled))
        };
    }

    private int ReadInteger(string name, string? key)
    {
        var entry = Find(name);
        return entry.Value switch
        {
            int value => value,
            Func<string, int> byKey => byKey(key ?? throw KeyRequired(entry, nameof(GetSelector))),
            _ => throw WrongMethod(entry, nameof(GetSelector))
        };
    }

    private static FeatureGateException KeyRequired(Entry entry, string method)
    {
        return new FeatureGateException(
            $"Feature '{entry.Name}' is of type {entry.Type}: it answers per key. Use {method}(name, key) with a user id, a tenant...");
    }

    private static FeatureGateException WrongMethod(Entry entry, string method)
    {
        return new FeatureGateException(
            $"Feature '{entry.Name}' is of type {entry.Type} and cannot be read with {method}.");
    }

    private Entry Find(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return _features.TryGetValue(name.Trim(), out var entry)
            ? entry
            : throw new FeatureGateException($"Feature '{name}' is not declared in the InMemoryFeatureGate.");
    }

    private void RaiseChanged(string name)
    {
        Changed?.Invoke(this, new FeatureGateChangedEventArgs([name]));
    }

    private sealed record Entry(string Name, FeatureType Type, object Value, string? Description, string? Owner);
}
