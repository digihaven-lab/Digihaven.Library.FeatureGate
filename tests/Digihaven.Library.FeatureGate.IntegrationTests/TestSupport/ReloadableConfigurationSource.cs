using Microsoft.Extensions.Configuration;

namespace Digihaven.Library.FeatureGate.IntegrationTests.TestSupport;

/// <summary>In-memory configuration whose content can be replaced, raising a real reload (like a saved appsettings file).</summary>
internal sealed class ReloadableConfigurationSource(IDictionary<string, string?> initial) : IConfigurationSource
{
    public ReloadableConfigurationProvider Provider { get; } = new(initial);

    public IConfigurationProvider Build(IConfigurationBuilder builder)
    {
        return Provider;
    }
}

internal sealed class ReloadableConfigurationProvider : ConfigurationProvider
{
    public ReloadableConfigurationProvider(IDictionary<string, string?> initial)
    {
        Replace(initial, false);
    }

    public void Replace(IDictionary<string, string?> values)
    {
        Replace(values, true);
    }

    private void Replace(IDictionary<string, string?> values, bool notify)
    {
        Data = new Dictionary<string, string?>(values, StringComparer.OrdinalIgnoreCase);
        if (notify)
        {
            OnReload();
        }
    }
}
