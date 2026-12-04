using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Application;

/// <summary>
///     Holds the effective features: the appsettings catalog with valid remote overrides on top.
///     Reads are lock-free (one immutable snapshot swapped atomically); writes are serialised.
///     <see cref="Changed" /> reports the features whose definition or value changed, after the write lock is released.
/// </summary>
internal sealed class FeatureSnapshotStore : IDisposable
{
    private readonly IDisposable _subscription;
    private readonly object _writeLock = new();
    private FeatureCatalog _baseCatalog;
    private volatile FeatureCatalog _current;

    private ImmutableDictionary<FeatureName, RemoteOverride> _overrides =
        ImmutableDictionary<FeatureName, RemoteOverride>.Empty;

    public FeatureSnapshotStore(IFeatureCatalogSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _baseCatalog = source.Current;
        _current = _baseCatalog;
        _subscription = source.Subscribe(ReplaceCatalog);
    }

    /// <summary>The effective features right now.</summary>
    public FeatureCatalog Current => _current;

    public void Dispose()
    {
        _subscription.Dispose();
    }

    /// <summary>Raised after a write changed at least one feature, with the changed (or removed) names.</summary>
    public event Action<IReadOnlyList<FeatureName>>? Changed;

    /// <summary>The remote value currently applied to <paramref name="name" />, if any.</summary>
    public bool TryGetRemote(FeatureName name, [NotNullWhen(true)] out RemoteOverride? remote)
    {
        return _overrides.TryGetValue(name, out remote);
    }

    /// <summary>
    ///     Replaces the appsettings catalog (hot reload). Remote overrides are kept only for features
    ///     that are still remote and still have the same type.
    /// </summary>
    public void ReplaceCatalog(FeatureCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        IReadOnlyList<FeatureName> changed;
        lock (_writeLock)
        {
            _baseCatalog = catalog;
            _overrides = _overrides
                .Where(o => catalog.TryGet(o.Key, out var feature) && feature.IsRemote &&
                            feature.Type == o.Value.Behaviour.Type)
                .ToImmutableDictionary();
            changed = Publish();
        }

        RaiseChanged(changed);
    }

    /// <summary>
    ///     Applies a remote value, received at <paramref name="fetchedAt" />, on top of the appsettings value.
    ///     Returns false when the feature is no longer remote.
    /// </summary>
    public bool ApplyRemote(FeatureName name, IFeatureBehaviour behaviour, DateTimeOffset fetchedAt)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(behaviour);

        IReadOnlyList<FeatureName> changed;
        lock (_writeLock)
        {
            if (!_baseCatalog.TryGet(name, out var feature) || !feature.IsRemote)
            {
                return false;
            }

            // Validates the type before anything is published.
            _ = feature.WithBehaviour(behaviour);

            _overrides = _overrides.SetItem(name, new RemoteOverride(behaviour, fetchedAt, false));
            changed = Publish();
        }

        RaiseChanged(changed);
        return true;
    }

    /// <summary>
    ///     After a failed refresh: keeps the current remote value of <paramref name="name" /> as its last known good value if
    ///     it
    ///     was received no more than <paramref name="maxAge" /> before <paramref name="now" />.
    /// </summary>
    /// <returns>The kept value, or null when there is none or it is too old (the caller then clears it).</returns>
    public RemoteOverride? KeepLastKnownGood(FeatureName name, DateTimeOffset now, TimeSpan maxAge)
    {
        ArgumentNullException.ThrowIfNull(name);

        lock (_writeLock)
        {
            if (!_overrides.TryGetValue(name, out var remote) || now - remote.FetchedAt > maxAge)
            {
                return null;
            }

            var kept = remote with { IsLastKnownGood = true };
            _overrides = _overrides.SetItem(name, kept);
            return kept;
        }
    }

    /// <summary>
    ///     Drops the last known good values older than their feature's <c>Fallback:LastKnownGoodMaxAge</c> (or whose feature
    ///     no
    ///     longer sets one): the appsettings value applies again. Values refreshed successfully are never dropped here.
    /// </summary>
    /// <returns>The features whose value was dropped.</returns>
    public IReadOnlyList<FeatureName> ExpireLastKnownGood(DateTimeOffset now)
    {
        List<FeatureName> expired;
        IReadOnlyList<FeatureName> changed = [];
        lock (_writeLock)
        {
            expired =
            [
                .. _overrides.Where(o => o.Value.IsLastKnownGood && IsTooOld(o.Key, o.Value, now)).Select(o => o.Key)
            ];

            if (expired.Count > 0)
            {
                _overrides = _overrides.RemoveRange(expired);
                changed = Publish();
            }
        }

        RaiseChanged(changed);
        return expired;
    }

    /// <summary>Drops the remote value of a feature: the appsettings value applies again.</summary>
    public void ClearRemote(FeatureName name)
    {
        ArgumentNullException.ThrowIfNull(name);

        IReadOnlyList<FeatureName> changed;
        lock (_writeLock)
        {
            if (!_overrides.ContainsKey(name))
            {
                return;
            }

            _overrides = _overrides.Remove(name);
            changed = Publish();
        }

        RaiseChanged(changed);
    }

    private bool IsTooOld(FeatureName name, RemoteOverride remote, DateTimeOffset now)
    {
        _baseCatalog.TryGet(name, out var feature);
        return feature!.Settings.Fallback.LastKnownGoodMaxAge is not { } maxAge || now - remote.FetchedAt > maxAge;
    }

    /// <summary>Swaps the snapshot and returns the features whose definition or value changed, or that disappeared.</summary>
    private List<FeatureName> Publish()
    {
        var previous = _current;
        var effective = _baseCatalog;
        foreach (var (name, remote) in _overrides)
        {
            effective.TryGet(name, out var feature);
            effective = effective.Replace(feature!.WithBehaviour(remote.Behaviour));
        }

        _current = effective;

        var changed = effective.Features
            .Where(f => !previous.TryGet(f.Name, out var before) || !before.IsEquivalentTo(f))
            .Select(f => f.Name)
            .ToList();
        changed.AddRange(previous.Names.Where(n => !effective.TryGet(n, out _)));
        return changed;
    }

    private void RaiseChanged(IReadOnlyList<FeatureName> changed)
    {
        if (changed.Count > 0)
        {
            Changed?.Invoke(changed);
        }
    }
}
