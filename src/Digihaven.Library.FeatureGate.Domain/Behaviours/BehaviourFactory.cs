using System.Globalization;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Scheduling;

namespace Digihaven.Library.FeatureGate.Domain.Behaviours;

/// <summary>
///     Builds a validated behaviour from a raw value. Single place where values are parsed,
///     so appsettings and remote sources follow exactly the same rules.
/// </summary>
internal static class BehaviourFactory
{
    private const string ExpiredValuePath = "ExpiredValue";

    public static IFeatureBehaviour Create(FeatureType type, RawFeatureValue raw)
    {
        ArgumentNullException.ThrowIfNull(raw);

        return type switch
        {
            FeatureType.Boolean => new BooleanBehaviour(ParseBoolean(RequireScalar(raw), "Value")),
            FeatureType.Percentage => new PercentageBehaviour(ParseDecimal(RequireScalar(raw), "Value")),
            FeatureType.Ranged => new RangedBehaviour(RequireList(raw).Select((w, i) => ParseDecimal(w, $"Value[{i}]"))
                .ToArray()),
            FeatureType.Selector => new SelectorBehaviour(ParseInteger(RequireScalar(raw), "Value")),
            FeatureType.StringSelector => new StringSelectorBehaviour(RequireScalar(raw)),
            FeatureType.ScheduledSelector => new ScheduledSelectorBehaviour(BuildSchedule(raw, ParseInteger)),
            FeatureType.ScheduledStringSelector => new ScheduledStringSelectorBehaviour(BuildSchedule(raw,
                (text, _) => text)),
            FeatureType.StickyPercentage => new StickyPercentageBehaviour(ParseDecimal(RequireScalar(raw), "Value")),
            FeatureType.StickyRanged => new StickyRangedBehaviour(RequireList(raw)
                .Select((w, i) => ParseDecimal(w, $"Value[{i}]")).ToArray()),
            _ => throw new InvalidFeatureDefinitionException($"Feature type '{type}' is not supported.")
        };
    }

    /// <summary>
    ///     Builds the expiry of a feature from its <c>ExpiresOn</c> and <c>ExpiredValue</c> keys, or returns null when neither
    ///     is set.
    ///     <c>ExpiredValue</c> is the value returned after expiry: a boolean for Boolean and (Sticky)Percentage, a bucket
    ///     between 1
    ///     and the number of weights for (Sticky)Ranged, an integer for Selector and ScheduledSelector, a string for the
    ///     string types. Scheduled types
    ///     may omit it: their <c>Default</c> applies.
    /// </summary>
    /// <param name="configured">The feature's appsettings behaviour, of the declared type.</param>
    /// <param name="expiresOn">The <c>ExpiresOn</c> key: a UTC date with a 'Z' suffix, or null.</param>
    /// <param name="expiredValue">The <c>ExpiredValue</c> key, or null.</param>
    public static FeatureExpiry? CreateExpiry(IFeatureBehaviour configured, string? expiresOn, string? expiredValue)
    {
        ArgumentNullException.ThrowIfNull(configured);

        if (expiresOn is null)
        {
            return expiredValue is null
                ? null
                : throw new InvalidFeatureDefinitionException(
                    "'ExpiredValue' is only allowed together with 'ExpiresOn'.");
        }

        var instant = UtcInstant.Parse(expiresOn, "ExpiresOn");
        IFeatureBehaviour expired = configured switch
        {
            IBooleanBehaviour =>
                new BooleanBehaviour(ParseBoolean(RequireExpiredValue(expiredValue), ExpiredValuePath)),
            IWeightedBehaviour weighted => new SelectorBehaviour(ParseBucket(RequireExpiredValue(expiredValue),
                weighted.Weights.Count)),
            ScheduledSelectorBehaviour scheduled => new SelectorBehaviour(
                expiredValue is null ? scheduled.Schedule.Default : ParseInteger(expiredValue, ExpiredValuePath)),
            IIntegerBehaviour => new SelectorBehaviour(
                ParseInteger(RequireExpiredValue(expiredValue), ExpiredValuePath)),
            ScheduledStringSelectorBehaviour scheduled => new StringSelectorBehaviour(expiredValue ??
                scheduled.Schedule.Default),
            _ => new StringSelectorBehaviour(RequireExpiredValue(expiredValue))
        };

        return new FeatureExpiry(instant, expired);
    }

    private static string RequireExpiredValue(string? expiredValue)
    {
        return expiredValue ??
               throw new InvalidFeatureDefinitionException("'ExpiredValue' is required when 'ExpiresOn' is set.");
    }

    private static int ParseBucket(string text, int buckets)
    {
        var bucket = ParseInteger(text, ExpiredValuePath);
        return bucket >= 1 && bucket <= buckets
            ? bucket
            : throw new InvalidFeatureDefinitionException(
                $"'{ExpiredValuePath}' must be a bucket between 1 and {buckets}, got {bucket}.");
    }

    private static string RequireScalar(RawFeatureValue raw)
    {
        return raw.Value ??
               throw new InvalidFeatureDefinitionException("'Value' is required and must be a single value.");
    }

    private static IReadOnlyList<string?> RequireList(RawFeatureValue raw)
    {
        return raw.Values ??
               throw new InvalidFeatureDefinitionException(
                   "'Value' is required and must be a list of weights, e.g. [10, 60, 30].");
    }

    private static Schedule<T> BuildSchedule<T>(RawFeatureValue raw, Func<string, string, T> parse)
    {
        if (raw.Default is null)
        {
            throw new InvalidFeatureDefinitionException("'Default' is required for scheduled features.");
        }

        var windows = (raw.Schedule ?? []).Select((window, index) =>
        {
            var path = $"Schedule[{index}]";
            var from = window.From ?? throw new InvalidFeatureDefinitionException($"'{path}:From' is required.");
            var value = window.Value ?? throw new InvalidFeatureDefinitionException($"'{path}:Value' is required.");

            return new ScheduleWindow<T>(
                UtcInstant.Parse(from, $"{path}:From"),
                window.To is null ? null : UtcInstant.Parse(window.To, $"{path}:To"),
                parse(value, $"{path}:Value"));
        }).ToList();

        return new Schedule<T>(parse(raw.Default, "Default"), windows);
    }

    private static bool ParseBoolean(string? text, string path)
    {
        return bool.TryParse(text, out var value)
            ? value
            : throw new InvalidFeatureDefinitionException($"'{path}' must be true or false, got '{text}'.");
    }

    private static int ParseInteger(string? text, string path)
    {
        return int.TryParse(text,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
            CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new InvalidFeatureDefinitionException($"'{path}' must be an integer, got '{text}'.");
    }

    private static decimal ParseDecimal(string? text, string path)
    {
        return decimal.TryParse(text,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite |
            NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new InvalidFeatureDefinitionException($"'{path}' must be a number, got '{text}'.");
    }
}
