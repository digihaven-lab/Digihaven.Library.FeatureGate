using System.Globalization;
using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Domain.Scheduling;

/// <summary>
///     A point in time that is guaranteed UTC. Parsing is strict: ISO 8601 with a 'Z' suffix is mandatory,
///     so local times, offsets and date-only values are rejected.
/// </summary>
internal sealed record UtcInstant
{
    private static readonly string[] Formats =
    [
        "yyyy-MM-dd'T'HH:mm'Z'",
        "yyyy-MM-dd'T'HH:mm:ss'Z'",
        "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"
    ];

    private UtcInstant(DateTimeOffset value)
    {
        Value = value;
    }

    public DateTimeOffset Value { get; }

    public static UtcInstant Parse(string text, string path)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (!DateTimeOffset.TryParseExact(
                text.Trim(),
                Formats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var value))
        {
            throw new InvalidFeatureDefinitionException(
                $"'{path}' value '{text}' is not a UTC date. Use ISO 8601 with a 'Z' suffix, e.g. 2026-12-01T00:00:00Z.");
        }

        return new UtcInstant(value);
    }

    public override string ToString()
    {
        return Value.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture);
    }
}
