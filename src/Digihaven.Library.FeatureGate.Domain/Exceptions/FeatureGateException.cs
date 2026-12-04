namespace Digihaven.Library.FeatureGate.Domain.Exceptions;

/// <summary>
///     Raised when a feature gate cannot be read: unknown feature, or a read method that does not match the feature type.
/// </summary>
public class FeatureGateException : Exception
{
    /// <summary>Creates the exception with a message.</summary>
    public FeatureGateException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the exception that caused it.</summary>
    public FeatureGateException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
