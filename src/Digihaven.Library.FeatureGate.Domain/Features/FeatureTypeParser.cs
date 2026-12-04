using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Domain.Features;

/// <summary>Parses the <c>Type</c> key. Only names are accepted (case-insensitive), never numbers.</summary>
internal static class FeatureTypeParser
{
    public static FeatureType Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidFeatureDefinitionException("'Type' is required.");
        }

        foreach (var type in Enum.GetValues<FeatureType>())
        {
            if (string.Equals(type.ToString(), text.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return type;
            }
        }

        throw new InvalidFeatureDefinitionException(
            $"'Type' value '{text}' is unknown. Expected one of: {string.Join(", ", Enum.GetNames<FeatureType>())}.");
    }
}
