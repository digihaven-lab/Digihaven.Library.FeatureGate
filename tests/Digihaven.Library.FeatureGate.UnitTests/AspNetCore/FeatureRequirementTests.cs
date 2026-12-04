using Digihaven.Library.FeatureGate.AspNetCore;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Testing;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Digihaven.Library.FeatureGate.UnitTests.AspNetCore;

public class FeatureRequirementTests
{
    private static DefaultHttpContext Context(Action<FeatureGateAspNetCoreOptions>? configure = null,
        bool withOptions = true)
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Debug).AddFakeLogging());
        services.AddInMemoryFeatureGate(g => g
            .WithBoolean("On", true)
            .WithBoolean("Off", false)
            .WithSelector("Version", 2)
            .WithSticky("Rollout", key => key == "alice"));
        if (withOptions)
        {
            services.AddFeatureGateAspNetCore(configure);
        }

        return new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
    }

    [Fact]
    public void Constructor_NoOrBlankFeature_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new FeatureRequirement(null!));
        Should.Throw<ArgumentException>(() => new FeatureRequirement([]));
        Should.Throw<ArgumentException>(() => new FeatureRequirement(["On", " "]));
    }

    [Fact]
    public void IsSatisfied_EveryFeatureMustBeEnabled()
    {
        var context = Context();

        new FeatureRequirement(["On"]).IsSatisfied(context).ShouldBeTrue();
        new FeatureRequirement(["On", "Off"]).IsSatisfied(context).ShouldBeFalse();
        new FeatureRequirement(["Off", "On"]).IsSatisfied(context).ShouldBeFalse();
    }

    [Fact]
    public void IsSatisfied_StickyFeature_UsesTheKeyResolver()
    {
        var requirement = new FeatureRequirement(["Rollout", "On"]);

        requirement.IsSatisfied(Context(o => o.KeyResolver = _ => "alice")).ShouldBeTrue();
        requirement.IsSatisfied(Context(o => o.KeyResolver = _ => "bob")).ShouldBeFalse();
    }

    [Fact]
    public void IsSatisfied_StickyFeatureWithoutKey_IsDisabledAndLogged()
    {
        var context = Context(o => o.KeyResolver = _ => null);

        new FeatureRequirement(["Rollout"]).IsSatisfied(context).ShouldBeFalse();

        var record = context.RequestServices.GetFakeLogCollector().GetSnapshot().ShouldHaveSingleItem();
        record.Level.ShouldBe(LogLevel.Debug);
        record.Id.Id.ShouldBe(1101);
        record.Message.ShouldContain("'Rollout'");
    }

    [Fact]
    public void IsSatisfied_StickyFeatureWithoutKeyNorLogging_IsDisabled()
    {
        var services = new ServiceCollection();
        services.AddInMemoryFeatureGate(g => g.WithSticky("Rollout", _ => true));
        var context = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };

        new FeatureRequirement(["Rollout"]).IsSatisfied(context).ShouldBeFalse();
    }

    [Fact]
    public void IsSatisfied_UndeclaredOrNonBooleanFeature_Throws()
    {
        var context = Context();

        Should.Throw<FeatureGateException>(() => new FeatureRequirement(["Unknown"]).IsSatisfied(context));
        Should.Throw<FeatureGateException>(() => new FeatureRequirement(["Version"]).IsSatisfied(context));
        Should.Throw<ArgumentNullException>(() => new FeatureRequirement(["On"]).IsSatisfied(null!));
    }

    [Fact]
    public void Options_WithoutRegistration_AreTheDefaults()
    {
        var options =
            FeatureRequirement.Options(new DefaultHttpContext
            {
                RequestServices = new ServiceCollection().BuildServiceProvider()
            });

        options.DisabledStatusCode.ShouldBe(StatusCodes.Status404NotFound);
        options.KeyResolver.ShouldBeNull();
    }
}
