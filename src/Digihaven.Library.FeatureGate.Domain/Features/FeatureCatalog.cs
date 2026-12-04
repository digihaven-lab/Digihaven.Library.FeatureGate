using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Domain.Features;

/// <summary>Immutable set of features, indexed by name.</summary>
internal sealed class FeatureCatalog
{
    // Case-insensitive lookup by span, built on first use: reads look a name up without allocating a FeatureName.
    private readonly Lazy<Dictionary<string, Feature>> _byName;
    private readonly ImmutableDictionary<FeatureName, Feature> _features;

    public FeatureCatalog(IEnumerable<Feature> features)
    {
        ArgumentNullException.ThrowIfNull(features);

        var builder = ImmutableDictionary.CreateBuilder<FeatureName, Feature>();
        foreach (var feature in features)
        {
            if (!builder.TryAdd(feature.Name, feature))
            {
                throw new InvalidFeatureDefinitionException($"Feature '{feature.Name}' is declared more than once.");
            }
        }

        _features = builder.ToImmutable();
        _byName = new Lazy<Dictionary<string, Feature>>(BuildLookup);
    }

    private FeatureCatalog(ImmutableDictionary<FeatureName, Feature> features)
    {
        _features = features;
        _byName = new Lazy<Dictionary<string, Feature>>(BuildLookup);
    }

    public static FeatureCatalog Empty { get; } = new(Array.Empty<Feature>());

    public IReadOnlyCollection<Feature> Features => [.. _features.Values];

    public IReadOnlyCollection<FeatureName> Names => [.. _features.Keys];

    public bool TryGet(FeatureName name, [NotNullWhen(true)] out Feature? feature)
    {
        return _features.TryGetValue(name, out feature);
    }

    /// <summary>Finds a feature by name (case-insensitive, no trimming) without allocating.</summary>
    public bool TryGet(ReadOnlySpan<char> name, [NotNullWhen(true)] out Feature? feature)
    {
        return _byName.Value.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(name, out feature);
    }

    /// <summary>Returns a catalog where the feature with the same name is replaced.</summary>
    public FeatureCatalog Replace(Feature feature)
    {
        ArgumentNullException.ThrowIfNull(feature);

        if (!_features.ContainsKey(feature.Name))
        {
            throw new InvalidFeatureDefinitionException($"Feature '{feature.Name}' is not declared.");
        }

        return new FeatureCatalog(_features.SetItem(feature.Name, feature));
    }

    private Dictionary<string, Feature> BuildLookup()
    {
        return _features.Values.ToDictionary(f => f.Name.Value, StringComparer.OrdinalIgnoreCase);
    }
}
