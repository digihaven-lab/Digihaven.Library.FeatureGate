namespace Digihaven.Library.FeatureGate.Application.Ports.Driven;

/// <summary>
///     A remote source of feature values (HTTP, database, ...). A feature uses it when its
///     <c>Remote:Source</c> equals <see cref="Name" /> (case-insensitive).
/// </summary>
/// <remarks>
///     Implementations may throw: failures are caught, logged, and the appsettings value is used instead.
/// </remarks>
public interface IFeatureValueProvider
{
    /// <summary>Name referenced by <c>Remote:Source</c>, e.g. "Http" or "Database".</summary>
    string Name { get; }

    /// <summary>
    ///     Returns the feature value as JSON in the shape of the feature type
    ///     (<c>true</c>, <c>25</c>, <c>[10,60,30]</c>, <c>2</c>, <c>"dark"</c>, or
    ///     <c>{"Default":..., "Schedule":[...]}</c> for scheduled features),
    ///     or null when the source has no value (the appsettings value is then used).
    /// </summary>
    Task<string?> FetchAsync(RemoteValueRequest request, CancellationToken cancellationToken);
}
