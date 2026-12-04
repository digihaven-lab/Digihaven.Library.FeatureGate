using System.Globalization;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Application;

/// <summary>Implements the driving port on top of the snapshot store.</summary>
internal sealed class FeatureGateService : IFeatureGate
{
    private readonly EvaluationContext _context;
    private readonly IFeatureGateDiagnostics _diagnostics;
    private readonly FeatureExpiryMonitor _expiry;
    private readonly FeatureSnapshotStore _store;
    private readonly RemoteFreshnessTracker _tracker;

    public FeatureGateService(
        FeatureSnapshotStore store,
        IRandomSource random,
        TimeProvider time,
        FeatureExpiryMonitor expiry,
        RemoteFreshnessTracker tracker,
        IFeatureGateDiagnostics diagnostics)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(expiry);
        ArgumentNullException.ThrowIfNull(tracker);
        ArgumentNullException.ThrowIfNull(diagnostics);

        _store = store;
        _context = new EvaluationContext(random, time);
        _expiry = expiry;
        _tracker = tracker;
        _diagnostics = diagnostics;

        _store.Changed += RaiseChanged;
        _expiry.Expired += name => RaiseChanged([name]);
    }

    public event EventHandler<FeatureGateChangedEventArgs>? Changed;

    public IReadOnlyCollection<string> Features => [.. _store.Current.Names.Select(n => n.Value)];

    public bool IsEnabled(string name)
    {
        return EvaluateBoolean(name, null);
    }

    public bool IsEnabled(string name, string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return EvaluateBoolean(name, key);
    }

    public int GetSelector(string name)
    {
        return EvaluateInteger(name, null);
    }

    public int GetSelector(string name, string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return EvaluateInteger(name, key);
    }

    public string GetStringSelector(string name)
    {
        var behaviour = Read<IStringBehaviour>(name, null, nameof(GetStringSelector), out var context, out var feature);
        var value = behaviour.Evaluate(context);
        if (_diagnostics.TracksEvaluations)
        {
            _diagnostics.FeatureEvaluated(feature.Name, feature.Type, null); // string values are unbounded
        }

        return value;
    }

    public string? GetDescription(string name)
    {
        return Find(name).Description;
    }

    public FeatureDetails GetDetails(string name)
    {
        var feature = Find(name);
        var remote = _store.TryGetRemote(feature.Name, out var applied) ? applied : null;
        var failure = _tracker.GetLastFailure(feature.Name);

        var source = feature.IsExpiredAt(_context.UtcNow) ? FeatureValueSource.Expired
            : remote is null ? FeatureValueSource.Appsettings
            : remote.IsLastKnownGood ? FeatureValueSource.LastKnownGood
            : FeatureValueSource.Remote;

        return new FeatureDetails(
            feature.Name.Value,
            feature.Type,
            source,
            feature.Description,
            feature.Owner,
            feature.Expiry?.ExpiresOn.Value,
            feature.Remote?.Source,
            feature.Remote?.Key,
            remote?.FetchedAt,
            _tracker.GetLastSuccess(feature.Name),
            failure?.At,
            failure?.Message);
    }

    /// <summary>
    ///     Finds the behaviour answering <paramref name="name" /> now and the context to evaluate it with: the shared context,
    ///     or, for a sticky behaviour, one carrying the stable roll of this feature and <paramref name="key" />.
    /// </summary>
    private bool EvaluateBoolean(string name, string? key)
    {
        var behaviour = Read<IBooleanBehaviour>(name, key, nameof(IsEnabled), out var context, out var feature);
        var value = behaviour.Evaluate(context);
        if (_diagnostics.TracksEvaluations)
        {
            _diagnostics.FeatureEvaluated(feature.Name, feature.Type, value ? "true" : "false");
        }

        return value;
    }

    private int EvaluateInteger(string name, string? key)
    {
        var behaviour = Read<IIntegerBehaviour>(name, key, nameof(GetSelector), out var context, out var feature);
        var value = behaviour.Evaluate(context);
        if (_diagnostics.TracksEvaluations)
        {
            _diagnostics.FeatureEvaluated(feature.Name, feature.Type, value.ToString(CultureInfo.InvariantCulture));
        }

        return value;
    }

    private TBehaviour Read<TBehaviour>(string name, string? key, string method, out IEvaluationContext context,
        out Feature feature)
        where TBehaviour : class, IFeatureBehaviour
    {
        feature = Find(name);
        var behaviour = Current(feature) as TBehaviour
                        ?? throw new FeatureGateException(
                            $"Feature '{feature.Name}' is of type {feature.Type} and cannot be read with {method}. {Hint(feature.Type)}");

        if (behaviour is not IStickyBehaviour)
        {
            context = _context;
        }
        else if (key is not null)
        {
            context = new KeyedEvaluationContext(_context, StickyHash.Roll(feature.Name, key));
        }
        else
        {
            throw new FeatureGateException(
                $"Feature '{feature.Name}' is of type {feature.Type}: it answers per key. Use {method}(name, key) with a user id, a tenant...");
        }

        return behaviour;
    }

    /// <summary>The behaviour answering now: the expired value once the feature has expired (reported once), else its value.</summary>
    private IFeatureBehaviour Current(Feature feature)
    {
        if (feature.Expiry is null)
        {
            return feature.Behaviour;
        }

        var now = _context.UtcNow;
        _expiry.Observe(feature, now);
        return feature.BehaviourAt(now);
    }

    private Feature Find(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        return _store.Current.TryGet(name.AsSpan().Trim(), out var feature)
            ? feature
            : throw new FeatureGateException($"Feature '{name}' is not declared under FeatureGate:Features.");
    }

    /// <summary>Calls every handler of <see cref="Changed" />; one that throws is reported and doesn't stop the others.</summary>
    private void RaiseChanged(IReadOnlyList<FeatureName> names)
    {
        if (Changed is not { } handlers)
        {
            return;
        }

        var args = new FeatureGateChangedEventArgs([.. names.Select(n => n.Value)]);
        foreach (var handler in handlers.GetInvocationList().Cast<EventHandler<FeatureGateChangedEventArgs>>())
        {
            try
            {
                handler(this, args);
            }
#pragma warning disable CA1031 // A failing handler must neither stop the others nor break the reload or polling thread.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                _diagnostics.ChangedHandlerFailed(exception);
            }
        }
    }

    private static string Hint(FeatureType type)
    {
        return type switch
        {
            FeatureType.Boolean or FeatureType.Percentage or FeatureType.StickyPercentage =>
                $"Use {nameof(IsEnabled)}.",
            FeatureType.Selector or FeatureType.Ranged or FeatureType.StickyRanged or FeatureType.ScheduledSelector =>
                $"Use {nameof(GetSelector)}.",
            _ => $"Use {nameof(GetStringSelector)}."
        };
    }
}
