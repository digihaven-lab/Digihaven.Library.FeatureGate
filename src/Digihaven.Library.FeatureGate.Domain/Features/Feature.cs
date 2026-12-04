using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Remote;
using Digihaven.Library.FeatureGate.Domain.Settings;

namespace Digihaven.Library.FeatureGate.Domain.Features;

/// <summary>
///     Aggregate root: a feature declared in appsettings, with its behaviour, optional remote binding,
///     its effective settings (feature overrides, then global settings, then library defaults), and an optional owner and
///     expiry.
/// </summary>
internal sealed class Feature
{
    public Feature(
        FeatureName name,
        FeatureType type,
        IFeatureBehaviour behaviour,
        string? description,
        RemoteBinding? remote,
        FeatureSettings settings,
        string? owner = null,
        FeatureExpiry? expiry = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(behaviour);
        ArgumentNullException.ThrowIfNull(settings);

        if (behaviour.Type != type)
        {
            throw new InvalidFeatureDefinitionException(
                $"Feature '{name}' is declared as {type} but received a {behaviour.Type} value.");
        }

        if (expiry is not null && ResultKind(expiry.ExpiredBehaviour) != ResultKind(behaviour))
        {
            throw new InvalidFeatureDefinitionException(
                $"Feature '{name}': the expired value is a {expiry.ExpiredBehaviour.Type} value, which {type} cannot return.");
        }

        Name = name;
        Type = type;
        Behaviour = behaviour;
        Description = string.IsNullOrWhiteSpace(description) ? null : description;
        Remote = remote;
        Settings = settings;
        Owner = string.IsNullOrWhiteSpace(owner) ? null : owner;
        Expiry = expiry;
    }

    public FeatureName Name { get; }

    public FeatureType Type { get; }

    public IFeatureBehaviour Behaviour { get; }

    public string? Description { get; }

    public RemoteBinding? Remote { get; }

    public FeatureSettings Settings { get; }

    /// <summary>Who owns the feature (free text from <c>Owner</c>), or null.</summary>
    public string? Owner { get; }

    /// <summary>When the feature expires and what it returns afterwards, or null if it never expires.</summary>
    public FeatureExpiry? Expiry { get; }

    public bool IsRemote => Remote is not null;

    public bool IsExpiredAt(DateTimeOffset instant)
    {
        return Expiry?.IsExpiredAt(instant) == true;
    }

    /// <summary>
    ///     The behaviour that answers at <paramref name="instant" />: the expired value once expired, otherwise
    ///     <see cref="Behaviour" />.
    /// </summary>
    public IFeatureBehaviour BehaviourAt(DateTimeOffset instant)
    {
        return Expiry is { } expiry && expiry.IsExpiredAt(instant) ? expiry.ExpiredBehaviour : Behaviour;
    }

    /// <summary>Returns a copy of this feature using another behaviour of the same type (a remote override).</summary>
    public Feature WithBehaviour(IFeatureBehaviour behaviour)
    {
        return new Feature(Name, Type, behaviour, Description, Remote, Settings, Owner, Expiry);
    }

    /// <summary>
    ///     True when <paramref name="other" /> declares the same feature with the same value: same name spelling, type,
    ///     behaviour,
    ///     description, owner, expiry, remote binding and settings.
    /// </summary>
    public bool IsEquivalentTo(Feature other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return string.Equals(Name.Value, other.Name.Value, StringComparison.Ordinal)
               && Type == other.Type
               && Behaviour.Equals(other.Behaviour)
               && Description == other.Description
               && Owner == other.Owner
               && Equals(Expiry, other.Expiry)
               && Equals(Remote, other.Remote)
               && Settings.Equals(other.Settings);
    }

    private static int ResultKind(IFeatureBehaviour behaviour)
    {
        return behaviour switch
        {
            IBooleanBehaviour => 0,
            IIntegerBehaviour => 1,
            _ => 2
        };
    }
}
