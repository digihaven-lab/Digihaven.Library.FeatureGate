using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.Domain.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Digihaven.Library.FeatureGate.AspNetCore;

/// <summary>
///     Features that must all be enabled for a request to go through. Shared by the MVC attribute and the endpoint filter.
///     Every service comes from the request's <see cref="HttpContext.RequestServices" />.
/// </summary>
internal sealed partial class FeatureRequirement
{
    public FeatureRequirement(IReadOnlyList<string> features)
    {
        ArgumentNullException.ThrowIfNull(features);

        if (features.Count == 0 || features.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("At least one feature name is required, and names must not be empty.",
                nameof(features));
        }

        Features = [.. features];
    }

    public IReadOnlyList<string> Features { get; }

    /// <summary>The options of the request's application, or the defaults when <c>AddFeatureGateAspNetCore</c> wasn't called.</summary>
    public static FeatureGateAspNetCoreOptions Options(HttpContext context)
    {
        return context.RequestServices.GetService<IOptions<FeatureGateAspNetCoreOptions>>()?.Value ??
               new FeatureGateAspNetCoreOptions();
    }

    /// <summary>True when every feature is enabled for this request.</summary>
    /// <exception cref="Domain.Exceptions.FeatureGateException">A feature is undeclared or isn't a boolean feature.</exception>
    public bool IsSatisfied(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var gate = context.RequestServices.GetRequiredService<IFeatureGate>();
        var key = Options(context).KeyResolver?.Invoke(context);

        foreach (var feature in Features)
        {
            if (!IsEnabled(context, gate, feature, key))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsEnabled(HttpContext context, IFeatureGate gate, string feature, string? key)
    {
        if (key is not null)
        {
            return gate.IsEnabled(feature, key);
        }

        if (gate.GetDetails(feature).Type == FeatureType.StickyPercentage)
        {
            var logger = context.RequestServices.GetService<ILogger<FeatureRequirement>>();
            if (logger is not null)
            {
                LogNoKey(logger, feature);
            }

            return false;
        }

        return gate.IsEnabled(feature);
    }

    [LoggerMessage(
        EventId = 1101,
        EventName = "StickyFeatureWithoutKey",
        Level = LogLevel.Debug,
        Message =
            "FeatureGate: '{Feature}' is a StickyPercentage feature and the request has no key (KeyResolver): it counts as disabled.")]
    private static partial void LogNoKey(ILogger logger, string feature);
}
