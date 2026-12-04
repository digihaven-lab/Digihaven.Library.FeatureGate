using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Digihaven.Library.FeatureGate.AspNetCore;

/// <summary>
///     Lets a controller or an action run only when every named feature is enabled; otherwise the request is answered with
///     <see cref="FeatureGateAspNetCoreOptions.DisabledStatusCode" /> (404 by default), before model binding. Several
///     attributes
///     all apply. For minimal APIs, use <c>.RequireFeature(...)</c>.
/// </summary>
/// <example>
///     <c>[FeatureGate("NewCheckout")] public IActionResult Checkout() =&gt; ...</c>
/// </example>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class FeatureGateAttribute : Attribute, IAsyncResourceFilter
{
    private readonly FeatureRequirement _requirement;

    /// <summary>Requires every feature in <paramref name="features" /> (Boolean, Percentage or StickyPercentage).</summary>
    /// <param name="features">The feature names, case-insensitive.</param>
    public FeatureGateAttribute(params string[] features)
    {
        _requirement = new FeatureRequirement(features);
    }

    /// <summary>The required features.</summary>
    public IReadOnlyList<string> Features => _requirement.Features;

    /// <inheritdoc />
    public Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (_requirement.IsSatisfied(context.HttpContext))
        {
            return next();
        }

        context.Result = new StatusCodeResult(FeatureRequirement.Options(context.HttpContext).DisabledStatusCode);
        return Task.CompletedTask;
    }
}
