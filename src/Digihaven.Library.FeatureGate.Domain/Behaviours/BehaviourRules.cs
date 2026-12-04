using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>Rules and picks shared by the random and sticky variants of Percentage and Ranged.</summary>
internal static class BehaviourRules
{
    public static decimal RequirePercentage(decimal percentage)
    {
        return percentage is < 0 or > 100
            ? throw new InvalidFeatureDefinitionException($"Percentage must be between 0 and 100, got {percentage}.")
            : percentage;
    }

    public static decimal[] RequireWeights(IReadOnlyList<decimal> weights)
    {
        ArgumentNullException.ThrowIfNull(weights);

        if (weights.Count == 0)
        {
            throw new InvalidFeatureDefinitionException("Ranged needs at least one weight.");
        }

        if (weights.Any(w => w < 0))
        {
            throw new InvalidFeatureDefinitionException("Ranged weights must not be negative.");
        }

        var total = weights.Sum();
        if (total != 100m)
        {
            throw new InvalidFeatureDefinitionException($"Ranged weights must sum to 100, got {total}.");
        }

        return [.. weights];
    }

    /// <summary>True when <paramref name="roll" /> (in [0, 1)) falls in the first <paramref name="percentage" />%.</summary>
    public static bool IsWithin(decimal percentage, double roll)
    {
        return (decimal)roll * 100m < percentage;
    }

    /// <summary>The 1-based bucket <paramref name="roll" /> (in [0, 1)) falls into.</summary>
    public static int PickBucket(decimal[] weights, double roll)
    {
        var position = (decimal)roll * 100m;
        var cumulative = 0m;

        for (var i = 0; i < weights.Length - 1; i++)
        {
            cumulative += weights[i];
            if (position < cumulative)
            {
                return i + 1;
            }
        }

        return weights.Length;
    }

    public static bool SameWeights(decimal[] first, decimal[] second)
    {
        return first.SequenceEqual(second);
    }

    public static int WeightsHashCode(decimal[] weights)
    {
        var hash = new HashCode();
        foreach (var weight in weights)
        {
            hash.Add(weight);
        }

        return hash.ToHashCode();
    }
}
