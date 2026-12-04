using Digihaven.Library.FeatureGate.AspNetCore;
using Digihaven.Library.FeatureGate.Testing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Digihaven.Library.FeatureGate.UnitTests.AspNetCore;

public class FeatureGateAttributeTests
{
    private static ResourceExecutingContext Context(int? disabledStatusCode = null)
    {
        var services = new ServiceCollection();
        services.AddInMemoryFeatureGate(g => g.WithBoolean("On", true).WithBoolean("Off", false));
        services.AddFeatureGateAspNetCore(o => o.DisabledStatusCode = disabledStatusCode ?? o.DisabledStatusCode);
        var http = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };

        return new ResourceExecutingContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), [], []);
    }

    private static ResourceExecutionDelegate Next(Action onCalled)
    {
        return () =>
        {
            onCalled();
            return Task.FromResult<ResourceExecutedContext>(null!);
        };
    }

    [Fact]
    public async Task OnResourceExecutionAsync_Enabled_RunsTheAction()
    {
        var called = false;
        var context = Context();

        await new FeatureGateAttribute("On").OnResourceExecutionAsync(context, Next(() => called = true));

        called.ShouldBeTrue();
        context.Result.ShouldBeNull();
    }

    [Theory]
    [InlineData(null, 404)]
    [InlineData(403, 403)]
    public async Task OnResourceExecutionAsync_Disabled_ShortCircuitsWithTheStatusCode(int? configured, int expected)
    {
        var called = false;
        var context = Context(configured);

        await new FeatureGateAttribute("On", "Off").OnResourceExecutionAsync(context, Next(() => called = true));

        called.ShouldBeFalse();
        context.Result.ShouldBeOfType<StatusCodeResult>().StatusCode.ShouldBe(expected);
    }

    [Fact]
    public async Task OnResourceExecutionAsync_NullArguments_Throw()
    {
        var attribute = new FeatureGateAttribute("On");

        await Should.ThrowAsync<ArgumentNullException>(() =>
            attribute.OnResourceExecutionAsync(null!, Next(() => { })));
        await Should.ThrowAsync<ArgumentNullException>(() => attribute.OnResourceExecutionAsync(Context(), null!));
    }

    [Fact]
    public void Features_AreTheConstructorArguments()
    {
        new FeatureGateAttribute("A", "B").Features.ShouldBe(["A", "B"]);
        Should.Throw<ArgumentException>(() => new FeatureGateAttribute());
    }
}
