using System.Globalization;
using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Remote;
using Digihaven.Library.FeatureGate.Domain.Settings;
using Microsoft.Extensions.Configuration;

namespace Digihaven.Library.FeatureGate.Adapters.Driven.Configuration;

/// <summary>
///     Reads the <c>FeatureGate</c> configuration section into a domain catalog.
///     Every error is collected and reported at once.
/// </summary>
internal static class FeatureGateConfigurationReader
{
    public const string SectionName = "FeatureGate";

    /// <param name="section">The <c>FeatureGate</c> section.</param>
    /// <param name="knownSources">Registered remote provider names, or null to skip that check.</param>
    /// <param name="root">
    ///     The root configuration, used to check that each <c>Database:ConnectionStringName</c> exists under
    ///     <c>ConnectionStrings</c>, or null to skip that check.
    /// </param>
    /// <param name="knownHttpClients">
    ///     Names of the HTTP clients declared in code (<c>AddHttpClient</c> / <c>UseExistingHttpClient</c>), or null to skip
    ///     the <c>Http:Client</c> check.
    /// </param>
    /// <exception cref="InvalidFeatureDefinitionException">The section breaks at least one rule.</exception>
    public static FeatureCatalog Read(
        IConfiguration section,
        IReadOnlyCollection<string>? knownSources,
        IConfiguration? root = null,
        IReadOnlyCollection<string>? knownHttpClients = null)
    {
        ArgumentNullException.ThrowIfNull(section);

        var errors = new List<string>();
        var global = ReadGlobalSettings(section.GetSection("Settings"), errors);

        var features = new List<Feature>();
        foreach (var child in section.GetSection("Features").GetChildren())
        {
            try
            {
                features.Add(ReadFeature(child, global, knownSources, root, knownHttpClients));
            }
            catch (InvalidFeatureDefinitionException exception)
            {
                errors.Add($"Feature '{child.Key}': {exception.Message}");
            }
        }

        if (errors.Count > 0)
        {
            throw new InvalidFeatureDefinitionException(errors);
        }

        return new FeatureCatalog(features);
    }

    private static SettingsOverride? ReadGlobalSettings(IConfigurationSection section, List<string> errors)
    {
        try
        {
            var global = ReadSettingsOverride(section);
            _ = FeatureSettings.Default.Apply(global);
            return global;
        }
        catch (InvalidFeatureDefinitionException exception)
        {
            errors.Add($"{SectionName}:Settings: {exception.Message}");
            return null;
        }
    }

    private static Feature ReadFeature(
        IConfigurationSection section,
        SettingsOverride? global,
        IReadOnlyCollection<string>? knownSources,
        IConfiguration? root,
        IReadOnlyCollection<string>? knownHttpClients)
    {
        var name = new FeatureName(section.Key);
        var type = FeatureTypeParser.Parse(section["Type"]);
        var behaviour = BehaviourFactory.Create(type, ReadRawValue(section));
        var remote = ReadRemote(section.GetSection("Remote"));
        var settings = FeatureSettings.Default.Apply(global)
            .Apply(ReadSettingsOverride(section.GetSection("Settings")));

        if (remote is not null)
        {
            if (knownSources is not null && !knownSources.Contains(remote.Source, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidFeatureDefinitionException(
                    $"'Remote:Source' '{remote.Source}' has no registered provider. Registered: {string.Join(", ", knownSources)}.");
            }

            if (string.Equals(remote.Source, BuiltInSources.Http, StringComparison.OrdinalIgnoreCase))
            {
                CheckHttp(settings.Http, knownHttpClients);
            }

            if (string.Equals(remote.Source, BuiltInSources.Database, StringComparison.OrdinalIgnoreCase))
            {
                CheckDatabaseConnection(settings.Database, root);
            }
        }

        var expiry = BehaviourFactory.CreateExpiry(behaviour, section["ExpiresOn"], section["ExpiredValue"]);

        return new Feature(name, type, behaviour, section["Description"], remote, settings, section["Owner"], expiry);
    }

    private static void CheckHttp(HttpSettings http, IReadOnlyCollection<string>? knownHttpClients)
    {
        if (http.BaseUrl is null)
        {
            throw new InvalidFeatureDefinitionException(
                "'Http:BaseUrl' is required (in the feature Settings or in FeatureGate:Settings) when 'Remote:Source' is Http.");
        }

        if (knownHttpClients is not null
            && http.ClientName is { } client
            && !knownHttpClients.Contains(client, StringComparer.OrdinalIgnoreCase))
        {
            throw new InvalidFeatureDefinitionException(
                $"'Http:Client' '{client}' is not registered. Declare it with AddFeatureGate(...).AddHttpClient(\"{client}\", ...) "
                + $"or .UseExistingHttpClient(\"{client}\").");
        }
    }

    private static void CheckDatabaseConnection(DatabaseSettings database, IConfiguration? root)
    {
        if (!database.HasConnection)
        {
            throw new InvalidFeatureDefinitionException(
                "'Database:ConnectionString' or 'Database:ConnectionStringName' is required (in the feature Settings or in "
                + "FeatureGate:Settings) when 'Remote:Source' is Database.");
        }

        if (root is not null
            && database.ConnectionStringName is { } name
            && string.IsNullOrWhiteSpace(root.GetConnectionString(name)))
        {
            throw new InvalidFeatureDefinitionException(
                $"'Database:ConnectionStringName' '{name}' is not found in 'ConnectionStrings'.");
        }
    }

    private static RawFeatureValue ReadRawValue(IConfigurationSection section)
    {
        var valueSection = section.GetSection("Value");
        var weights = valueSection.GetChildren().Select(c => c.Value).ToList();
        var schedule = section.GetSection("Schedule").GetChildren()
            .Select(w => new RawScheduleWindow(w["From"], w["To"], w["Value"]))
            .ToList();

        return new RawFeatureValue(
            valueSection.Value,
            valueSection.Value is null && weights.Count > 0 ? weights : null,
            section["Default"],
            schedule.Count > 0 ? schedule : null);
    }

    private static RemoteBinding? ReadRemote(IConfigurationSection section)
    {
        return section.Exists() ? new RemoteBinding(section["Source"], section["Key"]) : null;
    }

    private static SettingsOverride? ReadSettingsOverride(IConfigurationSection section)
    {
        if (!section.Exists())
        {
            return null;
        }

        var polling = section.GetSection("Polling");
        var healthCheck = section.GetSection("HealthCheck");
        var http = section.GetSection("Http");
        var database = section.GetSection("Database");
        var fallback = section.GetSection("Fallback");

        return new SettingsOverride(
            polling.Exists()
                ? new PollingOverride(
                    ParseBoolean(polling["Enabled"], "Polling:Enabled"),
                    ParseTimeSpan(polling["Interval"], "Polling:Interval"),
                    ParseTimeSpan(polling["Timeout"], "Polling:Timeout"),
                    ParseDecimal(polling["Jitter"], "Polling:Jitter"),
                    ParseTimeSpan(polling["MaxBackoff"], "Polling:MaxBackoff"))
                : null,
            healthCheck.Exists()
                ? new HealthCheckOverride(
                    ParseBoolean(healthCheck["Enabled"], "HealthCheck:Enabled"),
                    ParseTimeSpan(healthCheck["MaxStaleness"], "HealthCheck:MaxStaleness"))
                : null,
            http.Exists() ? new HttpOverride(ParseUri(http["BaseUrl"], "Http:BaseUrl"), http["Client"]) : null,
            database.Exists()
                ? new DatabaseOverride(database["ConnectionString"], database["ConnectionStringName"],
                    database["Query"])
                : null,
            fallback.Exists()
                ? new FallbackOverride(ParseTimeSpan(fallback["LastKnownGoodMaxAge"], "Fallback:LastKnownGoodMaxAge"))
                : null);
    }

    private static bool? ParseBoolean(string? text, string path)
    {
        return text switch
        {
            null => null,
            _ when bool.TryParse(text, out var value) => value,
            _ => throw new InvalidFeatureDefinitionException($"'{path}' must be true or false, got '{text}'.")
        };
    }

    private static TimeSpan? ParseTimeSpan(string? text, string path)
    {
        return text switch
        {
            null => null,
            _ when TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out var value) => value,
            _ => throw new InvalidFeatureDefinitionException(
                $"'{path}' must be a duration such as 00:00:30, got '{text}'.")
        };
    }

    private static decimal? ParseDecimal(string? text, string path)
    {
        return text switch
        {
            null => null,
            _ when decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) => value,
            _ => throw new InvalidFeatureDefinitionException($"'{path}' must be a number, got '{text}'.")
        };
    }

    private static Uri? ParseUri(string? text, string path)
    {
        return text switch
        {
            null => null,
            _ when Uri.TryCreate(text, UriKind.Absolute, out var value) => value,
            _ => throw new InvalidFeatureDefinitionException($"'{path}' must be an absolute URL, got '{text}'.")
        };
    }
}
