using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.Application.Ports.Driven;

/// <summary>Where feature definitions come from (appsettings), with change notifications for hot reload.</summary>
internal interface IFeatureCatalogSource
{
    /// <summary>The latest valid catalog.</summary>
    FeatureCatalog Current { get; }

    /// <summary>Calls <paramref name="listener" /> each time a new valid catalog is loaded.</summary>
    IDisposable Subscribe(Action<FeatureCatalog> listener);
}
