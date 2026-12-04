using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.UnitTests.TestSupport;

internal sealed class StubCatalogSource(FeatureCatalog initial) : IFeatureCatalogSource
{
    private Action<FeatureCatalog>? _listener;

    public bool SubscriptionDisposed { get; private set; }

    public FeatureCatalog Current { get; private set; } = initial;

    public IDisposable Subscribe(Action<FeatureCatalog> listener)
    {
        _listener = listener;
        return new Disposable(() => SubscriptionDisposed = true);
    }

    public void Push(FeatureCatalog catalog)
    {
        Current = catalog;
        _listener?.Invoke(catalog);
    }

    private sealed class Disposable(Action onDispose) : IDisposable
    {
        public void Dispose()
        {
            onDispose();
        }
    }
}
