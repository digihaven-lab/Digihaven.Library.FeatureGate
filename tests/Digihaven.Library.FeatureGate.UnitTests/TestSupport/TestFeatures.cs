using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Remote;
using Digihaven.Library.FeatureGate.Domain.Settings;

namespace Digihaven.Library.FeatureGate.UnitTests.TestSupport;

internal static class TestFeatures
{
    public static Feature Local(string name, IFeatureBehaviour behaviour, string? description = null)
    {
        return new Feature(new FeatureName(name), behaviour.Type, behaviour, description, null,
            FeatureSettings.Default);
    }

    public static Feature Remote(
        string name,
        IFeatureBehaviour behaviour,
        string source = "Stub",
        string? key = null,
        bool polling = true,
        TimeSpan? interval = null,
        TimeSpan? timeout = null,
        bool healthCheck = false,
        TimeSpan? maxStaleness = null,
        Uri? baseUrl = null,
        DatabaseSettings? database = null,
        TimeSpan? lastKnownGoodMaxAge = null)
    {
        var settings = new FeatureSettings(
            new PollingSettings(polling, interval ?? TimeSpan.FromSeconds(30), timeout ?? TimeSpan.FromSeconds(5)),
            new HealthCheckSettings(healthCheck, maxStaleness ?? TimeSpan.FromMinutes(5)),
            new HttpSettings(baseUrl),
            database ?? DatabaseSettings.Default,
            new FallbackSettings(lastKnownGoodMaxAge));

        return new Feature(new FeatureName(name), behaviour.Type, behaviour, null,
            new RemoteBinding(source, key ?? name.ToLowerInvariant()), settings);
    }

    public static FeatureCatalog Catalog(params Feature[] features)
    {
        return new FeatureCatalog(features);
    }
}
