using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.UnitTests.TestSupport;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Features;

public class FeatureCatalogTests
{
    [Fact]
    public void Constructor_IndexesFeaturesByCaseInsensitiveName()
    {
        var catalog = TestFeatures.Catalog(
            TestFeatures.Local("Checkout", new BooleanBehaviour(true)),
            TestFeatures.Local("Theme", new StringSelectorBehaviour("dark")));

        catalog.TryGet(new FeatureName("checkout"), out var feature).ShouldBeTrue();
        feature!.Name.Value.ShouldBe("Checkout");
        catalog.TryGet(new FeatureName("Unknown"), out _).ShouldBeFalse();
        catalog.Names.Select(n => n.Value).ShouldBe(["Checkout", "Theme"], true);
        catalog.Features.Count.ShouldBe(2);
    }

    [Fact]
    public void Constructor_DuplicateName_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => TestFeatures.Catalog(
                TestFeatures.Local("Checkout", new BooleanBehaviour(true)),
                TestFeatures.Local("CHECKOUT", new BooleanBehaviour(false))))
            .Message.ShouldContain("declared more than once");
    }

    [Fact]
    public void Constructor_Null_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new FeatureCatalog(null!));
    }

    [Fact]
    public void Empty_HasNoFeatures()
    {
        FeatureCatalog.Empty.Features.ShouldBeEmpty();
    }

    [Fact]
    public void Replace_ExistingFeature_ReturnsNewCatalogAndKeepsOriginal()
    {
        var original = TestFeatures.Catalog(TestFeatures.Local("Api", new SelectorBehaviour(1)));
        original.TryGet(new FeatureName("Api"), out var feature);

        var replaced = original.Replace(feature!.WithBehaviour(new SelectorBehaviour(9)));

        replaced.TryGet(new FeatureName("Api"), out var updated);
        updated!.Behaviour.ShouldBe(new SelectorBehaviour(9));
        original.TryGet(new FeatureName("Api"), out var untouched);
        untouched!.Behaviour.ShouldBe(new SelectorBehaviour(1));
    }

    [Fact]
    public void Replace_UnknownFeature_Throws()
    {
        var catalog = TestFeatures.Catalog(TestFeatures.Local("Api", new SelectorBehaviour(1)));

        Should.Throw<InvalidFeatureDefinitionException>(() =>
            catalog.Replace(TestFeatures.Local("Other", new SelectorBehaviour(1))));
        Should.Throw<ArgumentNullException>(() => catalog.Replace(null!));
    }

    [Fact]
    public void TryGet_Span_IsCaseInsensitiveAndWorksAfterReplace()
    {
        var catalog = new FeatureCatalog([TestFeatures.Local("ApiVersion", new SelectorBehaviour(1))]);

        catalog.TryGet("apiversion".AsSpan(), out var feature).ShouldBeTrue();
        feature!.Name.Value.ShouldBe("ApiVersion");
        catalog.TryGet("Unknown".AsSpan(), out _).ShouldBeFalse();

        var replaced = catalog.Replace(TestFeatures.Local("ApiVersion", new SelectorBehaviour(2)));
        replaced.TryGet("APIVERSION".AsSpan(), out var updated).ShouldBeTrue();
        updated!.Behaviour.ShouldBe(new SelectorBehaviour(2));
    }
}
