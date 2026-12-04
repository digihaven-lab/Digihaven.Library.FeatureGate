using System.Data.Common;
using System.Text.Json;
using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Remote;
using Microsoft.Extensions.Configuration;

namespace Digihaven.Library.FeatureGate.Adapters.Driven.Database;

/// <summary>
///     Built-in remote provider over ADO.NET: one query per feature (<c>Database:Query</c>), with <c>Remote:Key</c> bound
///     to the
///     <c>Key</c> parameter. The first column of the first row is the value:
///     a string is the raw JSON payload, another scalar is serialized to JSON, and no row (or <c>NULL</c>) means "no
///     remote value".
/// </summary>
internal sealed class DatabaseFeatureValueProvider : IFeatureValueProvider
{
    public const string ProviderName = BuiltInSources.Database;
    public const string KeyParameterName = "Key";
    private readonly IConfiguration _configuration;

    private readonly DbProviderFactory _factory;

    public DatabaseFeatureValueProvider(DbProviderFactory factory, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(configuration);

        _factory = factory;
        _configuration = configuration;
    }

    public string Name => ProviderName;

    public async Task<string?> FetchAsync(RemoteValueRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var settings = request.Database
                       ?? throw new FeatureGateException(
                           $"Feature '{request.FeatureName}' has no 'Database' settings.");

        var connection = _factory.CreateConnection()
                         ?? throw new FeatureGateException(
                             $"The database provider factory '{_factory.GetType().Name}' did not create a connection.");

        await using (connection.ConfigureAwait(false))
        {
            connection.ConnectionString = ResolveConnectionString(request.FeatureName, settings);
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);

            var command = connection.CreateCommand();
            await using (command.ConfigureAwait(false))
            {
#pragma warning disable CA2100 // The query comes from the application configuration (trusted); the key is a parameter.
                command.CommandText = settings.Query;
#pragma warning restore CA2100

                var key = command.CreateParameter();
                key.ParameterName = KeyParameterName;
                key.Value = request.Key;
                command.Parameters.Add(key);

                return ToPayload(await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false));
            }
        }
    }

    internal static string? ToPayload(object? value)
    {
        return value switch
        {
            null or DBNull => null,
            string text => text,
            _ => JsonSerializer.Serialize(value, value.GetType())
        };
    }

    private string ResolveConnectionString(string featureName, RemoteDatabaseSettings settings)
    {
        if (settings.ConnectionString is not null)
        {
            return settings.ConnectionString;
        }

        if (settings.ConnectionStringName is null)
        {
            throw new FeatureGateException(
                $"Feature '{featureName}' has no 'Database:ConnectionString' nor 'Database:ConnectionStringName'.");
        }

        var connectionString = _configuration.GetConnectionString(settings.ConnectionStringName);
        return string.IsNullOrWhiteSpace(connectionString)
            ? throw new FeatureGateException(
                $"Connection string '{settings.ConnectionStringName}' is not found in 'ConnectionStrings'.")
            : connectionString;
    }
}
