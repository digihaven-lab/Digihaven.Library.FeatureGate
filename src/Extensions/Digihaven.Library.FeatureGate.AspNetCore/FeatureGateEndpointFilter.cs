using Microsoft.AspNetCore.Http;

namespace Digihaven.Library.FeatureGate.AspNetCore;

/// <summary>The endpoint filter added by <c>.RequireFeature(...)</c>.</summary>
internal sealed class FeatureGateEndpointFilter : IEndpointFilter
{
    private readonly FeatureRequirement _requirement;

    public FeatureGateEndpointFilter(FeatureRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(requirement);
        _requirement = requirement;
    }

    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        return _requirement.IsSatisfied(context.HttpContext)
            ? next(context)
            : ValueTask.FromResult<object?>(
                Results.StatusCode(FeatureRequirement.Options(context.HttpContext).DisabledStatusCode));
    }
}
