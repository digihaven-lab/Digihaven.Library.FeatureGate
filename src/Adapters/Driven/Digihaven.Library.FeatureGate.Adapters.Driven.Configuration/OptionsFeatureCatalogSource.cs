using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Features;
using Microsoft.Extensions.Options;

namespace Digihaven.Library.FeatureGate.Adapters.Driven.Configuration;

/// <summary>
///     Catalog source backed by <c>IOptionsMonitor</c>. An invalid configuration fails at startup;
///     an invalid hot reload is reported and the previous catalog is kept.
/// </summary>
internal sealed class OptionsFeatureCatalogSource : IFeatureCatalogSource, IDisposable
{
    private readonly IFeatureGateDiagnostics _diagnostics;
    private readonly object _listenersLock = new();
    private readonly IDisposable? _registration;
    private volatile FeatureCatalog _current;
    private List<Action<FeatureCatalog>> _listeners = [];

    public OptionsFeatureCatalogSource(IOptionsMonitor<FeatureGateOptions> monitor, IFeatureGateDiagnostics diagnostics)
    {
        ArgumentNullException.ThrowIfNull(monitor);
        ArgumentNullException.ThrowIfNull(diagnostics);

        _diagnostics = diagnostics;

        var initial = monitor.CurrentValue;
        if (initial.Error is not null)
        {
            throw initial.Error;
        }

        _current = initial.Catalog ?? FeatureCatalog.Empty;
        _registration = monitor.OnChange(OnOptionsChanged);
    }

    public void Dispose()
    {
        _registration?.Dispose();
    }

    public FeatureCatalog Current => _current;

    public IDisposable Subscribe(Action<FeatureCatalog> listener)
    {
        ArgumentNullException.ThrowIfNull(listener);

        lock (_listenersLock)
        {
            _listeners = [.. _listeners, listener];
        }

        return new Subscription(() =>
        {
            lock (_listenersLock)
            {
                _listeners = [.. _listeners.Where(l => l != listener)];
            }
        });
    }

    private void OnOptionsChanged(FeatureGateOptions options)
    {
        if (options.Error is not null)
        {
            _diagnostics.CatalogReloadRejected(options.Error);
            return;
        }

        var catalog = options.Catalog ?? FeatureCatalog.Empty;
        _current = catalog;

        foreach (var listener in _listeners)
        {
            listener(catalog);
        }
    }

    private sealed class Subscription(Action onDispose) : IDisposable
    {
        private Action? _onDispose = onDispose;

        public void Dispose()
        {
            Interlocked.Exchange(ref _onDispose, null)?.Invoke();
        }
    }
}
