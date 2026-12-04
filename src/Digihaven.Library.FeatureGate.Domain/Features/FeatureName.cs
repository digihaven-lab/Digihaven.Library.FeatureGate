using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Domain.Features;

/// <summary>Name of a feature. Case-insensitive, like configuration keys.</summary>
internal sealed class FeatureName : IEquatable<FeatureName>
{
    public FeatureName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidFeatureDefinitionException("Feature name must not be empty.");
        }

        Value = value.Trim();
    }

    public string Value { get; }

    public bool Equals(FeatureName? other)
    {
        return other is not null && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);
    }

    public override bool Equals(object? obj)
    {
        return Equals(obj as FeatureName);
    }

    public override int GetHashCode()
    {
        return StringComparer.OrdinalIgnoreCase.GetHashCode(Value);
    }

    public override string ToString()
    {
        return Value;
    }
}
