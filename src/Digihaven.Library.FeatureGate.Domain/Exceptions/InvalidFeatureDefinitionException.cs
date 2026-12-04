namespace Digihaven.Library.FeatureGate.Domain.Exceptions;

/// <summary>
///     Raised when a feature definition (from appsettings or from a remote source) breaks a rule:
///     unknown type, weights not summing to 100, non-UTC date, overlapping windows, and so on.
/// </summary>
public sealed class InvalidFeatureDefinitionException : FeatureGateException
{
    /// <summary>Creates the exception for a single error.</summary>
    public InvalidFeatureDefinitionException(string message)
        : base(message)
    {
        Errors = [message];
    }

    /// <summary>Creates the exception for several errors, all reported at once.</summary>
    public InvalidFeatureDefinitionException(IReadOnlyList<string> errors)
        : base(BuildMessage(errors))
    {
        Errors = [.. errors];
    }

    /// <summary>Every error found, one entry per broken rule.</summary>
    public IReadOnlyList<string> Errors { get; }

    private static string BuildMessage(IReadOnlyList<string> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return "Invalid FeatureGate configuration:" + Environment.NewLine +
               string.Join(Environment.NewLine, errors.Select(e => " - " + e));
    }
}
