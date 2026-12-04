using Digihaven.Library.FeatureGate.Application.Ports.Driving;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Testing;

namespace Digihaven.Library.FeatureGate.UnitTests.Testing;

public class InMemoryFeatureGateTests
{
    private static InMemoryFeatureGate Gate()
    {
        return new InMemoryFeatureGate()
            .WithBoolean("NewCheckout", true, "New checkout flow", "team-checkout")
            .WithSelector("ApiVersion", 2)
            .WithString("Theme", "dark")
            .WithSticky("NewSearch", key => key == "alice")
            .WithStickySelector("Layout", key => key.Length);
    }

    [Fact]
    public void Reads_ReturnTheDeclaredValues_CaseInsensitively()
    {
        var gate = Gate();

        gate.IsEnabled("newcheckout").ShouldBeTrue();
        gate.IsEnabled(" NewCheckout ", "anyone").ShouldBeTrue(); // the key is ignored by non-sticky features
        gate.GetSelector("ApiVersion").ShouldBe(2);
        gate.GetSelector("ApiVersion", "anyone").ShouldBe(2);
        gate.GetStringSelector("Theme").ShouldBe("dark");
        gate.Features.Order().ShouldBe(["ApiVersion", "Layout", "NewCheckout", "NewSearch", "Theme"]);
    }

    [Fact]
    public void StickyFeatures_AnswerPerKey()
    {
        var gate = Gate();

        gate.IsEnabled("NewSearch", "alice").ShouldBeTrue();
        gate.IsEnabled("NewSearch", "bob").ShouldBeFalse();
        gate.GetSelector("Layout", "abc").ShouldBe(3);
    }

    [Fact]
    public void StickyFeatures_WithoutKey_Throw()
    {
        var gate = Gate();

        Should.Throw<FeatureGateException>(() => gate.IsEnabled("NewSearch")).Message
            .ShouldContain("Use IsEnabled(name, key)");
        Should.Throw<FeatureGateException>(() => gate.GetSelector("Layout")).Message
            .ShouldContain("Use GetSelector(name, key)");
    }

    [Fact]
    public void WrongMethodOrUnknownFeature_Throws()
    {
        var gate = Gate();

        Should.Throw<FeatureGateException>(() => gate.IsEnabled("ApiVersion")).Message
            .ShouldContain("cannot be read with IsEnabled");
        Should.Throw<FeatureGateException>(() => gate.GetSelector("Theme")).Message
            .ShouldContain("cannot be read with GetSelector");
        Should.Throw<FeatureGateException>(() => gate.GetStringSelector("NewCheckout")).Message
            .ShouldContain("cannot be read with GetStringSelector");
        Should.Throw<FeatureGateException>(() => gate.IsEnabled("Unknown")).Message.ShouldContain("not declared");
    }

    [Fact]
    public void InvalidArguments_Throw()
    {
        var gate = Gate();

        Should.Throw<ArgumentException>(() => gate.IsEnabled(" "));
        Should.Throw<ArgumentNullException>(() => gate.IsEnabled("NewCheckout", null!));
        Should.Throw<ArgumentNullException>(() => gate.GetSelector("ApiVersion", null!));
        Should.Throw<ArgumentException>(() => gate.WithBoolean("", true));
        Should.Throw<ArgumentNullException>(() => gate.WithString("Theme", null!));
        Should.Throw<ArgumentNullException>(() => gate.WithSticky("NewSearch", null!));
        Should.Throw<ArgumentNullException>(() => gate.WithStickySelector("Layout", null!));
        Should.Throw<ArgumentException>(() => gate.Remove(" "));
    }

    [Fact]
    public void DescriptionAndDetails_DescribeTheDeclaration()
    {
        var gate = Gate();

        gate.GetDescription("NewCheckout").ShouldBe("New checkout flow");
        gate.GetDescription("ApiVersion").ShouldBeNull();

        var details = gate.GetDetails("newcheckout");
        details.Name.ShouldBe("NewCheckout");
        details.Type.ShouldBe(FeatureType.Boolean);
        details.ValueSource.ShouldBe(FeatureValueSource.Appsettings);
        details.Owner.ShouldBe("team-checkout");
        gate.GetDetails("NewSearch").Type.ShouldBe(FeatureType.StickyPercentage);
        gate.GetDetails("Layout").Type.ShouldBe(FeatureType.StickyRanged);
    }

    [Fact]
    public void Changes_RaiseChanged()
    {
        var gate = Gate();
        var raised = new List<(object? Sender, IReadOnlyCollection<string> Features)>();
        gate.Changed += (sender, args) => raised.Add((sender, args.Features));

        gate.WithBoolean("NewCheckout", false);
        gate.Remove("theme");
        gate.Remove("Unknown"); // nothing to remove: no event

        gate.IsEnabled("NewCheckout").ShouldBeFalse();
        Should.Throw<FeatureGateException>(() => gate.GetStringSelector("Theme"));
        raised.Select(r => r.Features.Single()).ShouldBe(["NewCheckout", "Theme"]);
        raised.ShouldAllBe(r => ReferenceEquals(r.Sender, gate));
    }
}
