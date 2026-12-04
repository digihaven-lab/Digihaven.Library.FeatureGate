using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Application;

/// <summary>
///     Use case: fetch the remote value of one feature, validate it and apply it.
///     Any failure (error, timeout, invalid payload) is reported. The last good remote value is then kept if the feature's
///     <c>Fallback:LastKnownGoodMaxAge</c> allows it; otherwise the appsettings value applies again. Never throws, except
///     when
///     <c>cancellationToken</c> itself is cancelled.
/// </summary>
internal sealed class RefreshRemoteValue
{
    private readonly IFeatureGateDiagnostics _diagnostics;
    private readonly IRemoteValueParser _parser;
    private readonly Dictionary<string, IFeatureValueProvider> _providers = new(StringComparer.OrdinalIgnoreCase);
    private readonly FeatureSnapshotStore _store;
    private readonly TimeProvider _time;
    private readonly RemoteFreshnessTracker _tracker;

    public RefreshRemoteValue(
        IEnumerable<IFeatureValueProvider> providers,
        IRemoteValueParser parser,
        FeatureSnapshotStore store,
        RemoteFreshnessTracker tracker,
        IFeatureGateDiagnostics diagnostics,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(providers);

        foreach (var provider in providers)
        {
            if (!_providers.TryAdd(provider.Name, provider))
            {
                throw new FeatureGateException(
                    $"Several remote providers are registered with the name '{provider.Name}'.");
            }
        }

        _parser = parser;
        _store = store;
        _tracker = tracker;
        _diagnostics = diagnostics;
        _time = time;
    }

    public async Task<bool> ExecuteAsync(Feature feature, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(feature);

        if (feature.Remote is not { } remote)
        {
            return false;
        }

        using var scope = _diagnostics.BeginRemoteFetch(feature.Name, remote.Source);

        if (!_providers.TryGetValue(remote.Source, out var provider))
        {
            return Fail(feature, scope,
                new FeatureGateException($"No remote provider is registered with the name '{remote.Source}'."));
        }

        using var timeout = new CancellationTokenSource(feature.Settings.Polling.Timeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        try
        {
            var database = feature.Settings.Database;
            var request = new RemoteValueRequest(
                feature.Name.Value,
                remote.Key,
                feature.Type,
                feature.Settings.Http.BaseUrl,
                new RemoteDatabaseSettings(database.ConnectionString, database.ConnectionStringName, database.Query),
                feature.Settings.Http.ClientName);
            var payload = await provider.FetchAsync(request, linked.Token).ConfigureAwait(false);

            if (payload is null)
            {
                _store.ClearRemote(feature.Name);
            }
            else
            {
                _store.ApplyRemote(feature.Name, _parser.Parse(feature, payload), _time.GetUtcNow());
            }

            _tracker.RecordSuccess(feature.Name);
            scope.Succeeded(payload is not null);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
        {
            return Fail(feature, scope, new TimeoutException(
                $"Remote value of feature '{feature.Name}' was not received within {feature.Settings.Polling.Timeout}.",
                exception));
        }
#pragma warning disable CA1031 // A remote failure must never reach the caller: the appsettings value applies instead.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            return Fail(feature, scope, exception);
        }
    }

    private bool Fail(Feature feature, IRemoteFetchScope scope, Exception exception)
    {
        var kept = feature.Settings.Fallback.LastKnownGoodMaxAge is { } maxAge
            ? _store.KeepLastKnownGood(feature.Name, _time.GetUtcNow(), maxAge)
            : null;

        if (kept is null)
        {
            _store.ClearRemote(feature.Name);
        }

        _tracker.RecordFailure(feature.Name, exception.Message);

        scope.Failed(exception, kept?.FetchedAt);
        return false;
    }
}
