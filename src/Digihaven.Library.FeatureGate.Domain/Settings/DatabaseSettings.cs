using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.Domain.Settings;

/// <summary>
///     Effective database settings of a remote feature.
///     The connection (<c>ConnectionString</c> or <c>ConnectionStringName</c>) is a single property: a level that sets
///     either one replaces the whole connection of the lower level. Setting both at the same level is invalid.
/// </summary>
internal sealed record DatabaseSettings
{
    public const string DefaultQuery = "SELECT Value FROM FeatureGateValues WHERE FeatureKey = @Key";

    public DatabaseSettings(string? connectionString, string? connectionStringName, string? query)
    {
        if (connectionString is not null && string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidFeatureDefinitionException("'Database:ConnectionString' must not be empty.");
        }

        if (connectionStringName is not null && string.IsNullOrWhiteSpace(connectionStringName))
        {
            throw new InvalidFeatureDefinitionException("'Database:ConnectionStringName' must not be empty.");
        }

        if (connectionString is not null && connectionStringName is not null)
        {
            throw new InvalidFeatureDefinitionException(
                "'Database:ConnectionString' and 'Database:ConnectionStringName' cannot both be set at the same level.");
        }

        if (string.IsNullOrWhiteSpace(query))
        {
            throw new InvalidFeatureDefinitionException("'Database:Query' must not be empty.");
        }

        ConnectionString = connectionString;
        ConnectionStringName = connectionStringName;
        Query = query;
    }

    public static DatabaseSettings Default { get; } = new(null, null, DefaultQuery);

    public string? ConnectionString { get; }

    public string? ConnectionStringName { get; }

    public string Query { get; }

    public bool HasConnection => ConnectionString is not null || ConnectionStringName is not null;

    public DatabaseSettings Apply(DatabaseOverride? overrides)
    {
        if (overrides is null || (overrides.ConnectionString is null && overrides.ConnectionStringName is null &&
                                  overrides.Query is null))
        {
            return this;
        }

        var replacesConnection = overrides.ConnectionString is not null || overrides.ConnectionStringName is not null;

        return new DatabaseSettings(
            replacesConnection ? overrides.ConnectionString : ConnectionString,
            replacesConnection ? overrides.ConnectionStringName : ConnectionStringName,
            overrides.Query ?? Query);
    }
}
