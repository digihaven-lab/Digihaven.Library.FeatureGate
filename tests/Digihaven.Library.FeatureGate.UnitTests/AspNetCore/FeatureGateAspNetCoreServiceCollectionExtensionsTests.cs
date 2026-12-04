using Digihaven.Library.FeatureGate.AspNetCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Digihaven.Library.FeatureGate.UnitTests.AspNetCore;

public class FeatureGateAspNetCoreServiceCollectionExtensionsTests
{
    [Fact]
    public void AddFeatureGateAspNetCore_AppliesTheConfiguration()
    {
        var services = new ServiceCollection();
        Func<HttpContext, string?> resolver = _ => "key";

        services.AddFeatureGateAspNetCore(o =>
        {
            o.KeyResolver = resolver;
            o.DisabledStatusCode = 403;
        }).ShouldBeSameAs(services);

        var options = services.BuildServiceProvider().GetRequiredService<IOptions<FeatureGateAspNetCoreOptions>>()
            .Value;
        options.KeyResolver.ShouldBeSameAs(resolver);
        options.DisabledStatusCode.ShouldBe(403);
    }

    [Fact]
    public void AddFeatureGateAspNetCore_WithoutConfiguration_KeepsTheDefaults()
    {
        var services = new ServiceCollection();

        services.AddFeatureGateAspNetCore();

        var options = services.BuildServiceProvider().GetRequiredService<IOptions<FeatureGateAspNetCoreOptions>>()
            .Value;
        options.KeyResolver.ShouldBeNull();
        options.DisabledStatusCode.ShouldBe(404);
    }

    [Fact]
    public void AddFeatureGateAspNetCore_NullServices_Throws()
    {
        Should.Throw<ArgumentNullException>(() => ((IServiceCollection)null!).AddFeatureGateAspNetCore());
    }
}
