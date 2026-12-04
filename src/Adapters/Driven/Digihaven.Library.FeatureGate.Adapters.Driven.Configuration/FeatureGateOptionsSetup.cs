using Digihaven.Library.FeatureGate.Application.Ports.Driven;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Digihaven.Library.FeatureGate.Adapters.Driven.Configuration;

/// <summary>Fills <see cref="FeatureGateOptions" /> from the <c>FeatureGate</c> section each time options are (re)built.</summary>
internal sealed class FeatureGateOptionsSetup : IConfigureOptions<FeatureGateOptions>
{
    private readonly Func<IReadOnlyCollection<string>>? _knownHttpClients;
    private readonly IReadOnlyCollection<string> _knownSources;
    private readonly IConfiguration? _root;
    private readonly IConfiguration _section;

    /// <param name="section">The <c>FeatureGate</c> section.</param>
    /// <param name="providers">The registered remote providers.</param>
    /// <param name="root">The root configuration, holding <c>ConnectionStrings</c>.</param>
    /// <param name="knownHttpClients">
    ///     Returns the names of the HTTP clients declared in code, checked against <c>Http:Client</c>; null skips that check.
    /// </param>
    public FeatureGateOptionsSetup(
        IConfiguration section,
        IEnumerable<IFeatureValueProvider> providers,
        IConfiguration? root = null,
        Func<IReadOnlyCollection<string>>? knownHttpClients = null)
    {
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(providers);

        _section = section;
        _knownSources = [.. providers.Select(p => p.Name)];
        _root = root;
        _knownHttpClients = knownHttpClients;
    }

    public void Configure(FeatureGateOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        try
        {
            options.Catalog =
                FeatureGateConfigurationReader.Read(_section, _knownSources, _root, _knownHttpClients?.Invoke());
            options.Error = null;
        }
        catch (InvalidFeatureDefinitionException exception)
        {
            options.Catalog = null;
            options.Error = exception;
        }
    }
}
