using Microsoft.Extensions.Configuration;

namespace Digihaven.Library.FeatureGate.UnitTests.TestSupport;

internal static class InMemoryConfiguration
{
    /// <summary>Builds a root configuration; keys are relative to the root (e.g. "FeatureGate:Features:A:Type").</summary>
    public static IConfigurationRoot Build(params (string Key, string? Value)[] values)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(v => new KeyValuePair<string, string?>(v.Key, v.Value)))
            .Build();
    }

    /// <summary>Builds the FeatureGate section directly; keys are relative to it (e.g. "Features:A:Type").</summary>
    public static IConfigurationSection Section(params (string Key, string? Value)[] values)
    {
        return Build([.. values.Select(v => ("FeatureGate:" + v.Key, v.Value))]).GetSection("FeatureGate");
    }
}
