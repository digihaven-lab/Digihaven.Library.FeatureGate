using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Domain.Remote;

/// <summary>Links a feature to a remote source: which provider (<see cref="Source" />) and which key to ask for.</summary>
internal sealed record RemoteBinding
{
    public RemoteBinding(string? source, string? key)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            throw new InvalidFeatureDefinitionException("'Remote:Source' is required.");
        }

        if (string.IsNullOrWhiteSpace(key))
        {
            throw new InvalidFeatureDefinitionException("'Remote:Key' is required.");
        }

        Source = source.Trim();
        Key = key.Trim();
    }

    public string Source { get; }

    public string Key { get; }
}
