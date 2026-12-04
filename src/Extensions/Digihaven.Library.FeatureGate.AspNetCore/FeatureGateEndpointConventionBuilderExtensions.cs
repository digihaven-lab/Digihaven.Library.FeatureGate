using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace Digihaven.Library.FeatureGate.AspNetCore;

/// <summary>Gates minimal API endpoints and route groups behind features.</summary>
public static class FeatureGateEndpointConventionBuilderExtensions
{
    /// <summary>
    ///     Lets the endpoint (or every endpoint of the group) run only when every feature in <paramref name="features" /> is
    ///     enabled;
    ///     otherwise the request is answered with <see cref="FeatureGateAspNetCoreOptions.DisabledStatusCode" /> (404 by
    ///     default).
    /// </summary>
    /// <param name="builder">The endpoint or route group.</param>
    /// <param name="features">The feature names (Boolean, Percentage or StickyPercentage), case-insensitive.</param>
    /// <example>
    ///     <c>app.MapPost("/checkout", Checkout).RequireFeature("NewCheckout");</c>
    /// </example>
    public static TBuilder RequireFeature<TBuilder>(this TBuilder builder, params string[] features)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder.AddEndpointFilter(new FeatureGateEndpointFilter(new FeatureRequirement(features)));
    }
}
