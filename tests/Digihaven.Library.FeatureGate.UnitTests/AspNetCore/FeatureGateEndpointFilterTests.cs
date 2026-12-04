using Digihaven.Library.FeatureGate.AspNetCore;
using Digihaven.Library.FeatureGate.Testing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;

namespace Digihaven.Library.FeatureGate.UnitTests.AspNetCore;

public class FeatureGateEndpointFilterTests
{
    private static readonly EndpointFilterDelegate Next = _ => ValueTask.FromResult<object?>("handler result");

    private static DefaultEndpointFilterInvocationContext Context()
    {
        var services = new ServiceCollection();
        services.AddInMemoryFeatureGate(g => g.WithBoolean("On", true).WithBoolean("Off", false));

        return new DefaultEndpointFilterInvocationContext(new DefaultHttpContext
        {
            RequestServices = services.BuildServiceProvider()
        });
    }

    [Fact]
    public async Task InvokeAsync_Enabled_CallsTheHandler()
    {
        var result = await new FeatureGateEndpointFilter(new FeatureRequirement(["On"])).InvokeAsync(Context(), Next);

        result.ShouldBe("handler result");
    }

    [Fact]
    public async Task InvokeAsync_Disabled_ReturnsTheStatusCode()
    {
        var result = await new FeatureGateEndpointFilter(new FeatureRequirement(["Off"])).InvokeAsync(Context(), Next);

        result.ShouldBeOfType<StatusCodeHttpResult>().StatusCode.ShouldBe(StatusCodes.Status404NotFound);
    }

    [Fact]
    public async Task NullArguments_Throw()
    {
        var filter = new FeatureGateEndpointFilter(new FeatureRequirement(["On"]));

        Should.Throw<ArgumentNullException>(() => new FeatureGateEndpointFilter(null!));
        await Should.ThrowAsync<ArgumentNullException>(async () => await filter.InvokeAsync(null!, Next));
        await Should.ThrowAsync<ArgumentNullException>(async () => await filter.InvokeAsync(Context(), null!));
    }
}
