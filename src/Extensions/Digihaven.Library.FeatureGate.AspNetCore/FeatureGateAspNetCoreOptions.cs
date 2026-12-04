using Microsoft.AspNetCore.Http;

namespace Digihaven.Library.FeatureGate.AspNetCore;

/// <summary>How <c>[FeatureGate]</c> and <c>.RequireFeature(...)</c> evaluate features and answer when one is disabled.</summary>
public sealed class FeatureGateAspNetCoreOptions
{
    /// <summary>
    ///     Gives the key of the current request (a user id, a tenant...), used to read features with
    ///     <c>IsEnabled(name, key)</c> so that <c>StickyPercentage</c> features answer per key. When it is not set, or returns
    ///     null,
    ///     a sticky feature counts as disabled; the other types don't need a key.
    /// </summary>
    /// <example>
    ///     <c>options.KeyResolver = context =&gt; context.User.FindFirstValue(ClaimTypes.NameIdentifier);</c>
    /// </example>
    public Func<HttpContext, string?>? KeyResolver { get; set; }

    /// <summary>
    ///     The status code returned when a required feature is disabled. Defaults to 404, as if the endpoint didn't
    ///     exist.
    /// </summary>
    public int DisabledStatusCode { get; set; } = StatusCodes.Status404NotFound;
}
