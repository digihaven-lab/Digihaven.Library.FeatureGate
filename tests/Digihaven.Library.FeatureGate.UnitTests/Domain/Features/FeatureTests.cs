using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Remote;
using Digihaven.Library.FeatureGate.Domain.Scheduling;
using Digihaven.Library.FeatureGate.Domain.Settings;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Features;

public class FeatureTests
{
    private static readonly FeatureName Name = new("ApiVersion");

    [Fact]
    public void Constructor_ValidArguments_ExposesThem()
    {
        var behaviour = new SelectorBehaviour(2);
        var remote = new RemoteBinding("Http", "api-version");

        var feature = new Feature(Name, FeatureType.Selector, behaviour, "API version", remote,
            FeatureSettings.Default);

        feature.Name.ShouldBe(Name);
        feature.Type.ShouldBe(FeatureType.Selector);
        feature.Behaviour.ShouldBe(behaviour);
        feature.Description.ShouldBe("API version");
        feature.Remote.ShouldBe(remote);
        feature.IsRemote.ShouldBeTrue();
        feature.Settings.ShouldBe(FeatureSettings.Default);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void Constructor_BlankDescription_IsNull(string? description)
    {
        var feature = new Feature(Name, FeatureType.Selector, new SelectorBehaviour(1), description, null,
            FeatureSettings.Default);

        feature.Description.ShouldBeNull();
        feature.IsRemote.ShouldBeFalse();
    }

    [Fact]
    public void Constructor_BehaviourOfAnotherType_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new Feature(Name, FeatureType.Selector,
                new BooleanBehaviour(true), null, null, FeatureSettings.Default))
            .Message.ShouldContain("declared as Selector but received a Boolean value");
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        Should.Throw<ArgumentNullException>(() =>
            new Feature(null!, FeatureType.Selector, new SelectorBehaviour(1), null, null, FeatureSettings.Default));
        Should.Throw<ArgumentNullException>(() =>
            new Feature(Name, FeatureType.Selector, null!, null, null, FeatureSettings.Default));
        Should.Throw<ArgumentNullException>(() =>
            new Feature(Name, FeatureType.Selector, new SelectorBehaviour(1), null, null, null!));
    }

    [Fact]
    public void WithBehaviour_SameType_ReturnsCopyWithNewBehaviour()
    {
        var remote = new RemoteBinding("Http", "key");
        var feature = new Feature(Name, FeatureType.Selector, new SelectorBehaviour(1), "desc", remote,
            FeatureSettings.Default);

        var copy = feature.WithBehaviour(new SelectorBehaviour(5));

        copy.ShouldNotBeSameAs(feature);
        copy.Behaviour.ShouldBe(new SelectorBehaviour(5));
        copy.Description.ShouldBe("desc");
        copy.Remote.ShouldBe(remote);
        feature.Behaviour.ShouldBe(new SelectorBehaviour(1));
    }

    [Fact]
    public void WithBehaviour_OtherType_Throws()
    {
        var feature = new Feature(Name, FeatureType.Selector, new SelectorBehaviour(1), null, null,
            FeatureSettings.Default);

        Should.Throw<InvalidFeatureDefinitionException>(() => feature.WithBehaviour(new StringSelectorBehaviour("x")));
    }

    private static FeatureExpiry ExpiresIn2027(IFeatureBehaviour expired)
    {
        return new FeatureExpiry(UtcInstant.Parse("2027-01-01T00:00:00Z", "ExpiresOn"), expired);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(" ", null)]
    [InlineData("team-checkout", "team-checkout")]
    public void Constructor_Owner_IsKeptUnlessBlank(string? owner, string? expected)
    {
        new Feature(Name, FeatureType.Selector, new SelectorBehaviour(1), null, null, FeatureSettings.Default, owner)
            .Owner.ShouldBe(expected);
    }

    [Fact]
    public void Constructor_ExpiredValueOfAnotherResultKind_Throws()
    {
        Should.Throw<InvalidFeatureDefinitionException>(() =>
                new Feature(Name, FeatureType.Selector, new SelectorBehaviour(1), null, null, FeatureSettings.Default,
                    expiry: ExpiresIn2027(new StringSelectorBehaviour("x"))))
            .Message.ShouldContain("cannot return");
        Should.Throw<InvalidFeatureDefinitionException>(() =>
            new Feature(Name, FeatureType.Boolean, new BooleanBehaviour(true), null, null, FeatureSettings.Default,
                expiry: ExpiresIn2027(new SelectorBehaviour(1))));
    }

    [Fact]
    public void BehaviourAt_ReturnsExpiredValueFromExpiresOn()
    {
        var feature = new Feature(Name, FeatureType.Percentage, new PercentageBehaviour(50), null, null,
            FeatureSettings.Default,
            expiry: ExpiresIn2027(new BooleanBehaviour(false)));
        var before = new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);
        var after = new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);

        feature.IsExpiredAt(before).ShouldBeFalse();
        feature.BehaviourAt(before).ShouldBe(new PercentageBehaviour(50));
        feature.IsExpiredAt(after).ShouldBeTrue();
        feature.BehaviourAt(after).ShouldBe(new BooleanBehaviour(false));
    }

    [Fact]
    public void BehaviourAt_WithoutExpiry_ReturnsBehaviour()
    {
        var feature = new Feature(Name, FeatureType.Selector, new SelectorBehaviour(1), null, null,
            FeatureSettings.Default);

        feature.Expiry.ShouldBeNull();
        feature.IsExpiredAt(DateTimeOffset.MaxValue).ShouldBeFalse();
        feature.BehaviourAt(DateTimeOffset.MaxValue).ShouldBe(new SelectorBehaviour(1));
    }

    [Fact]
    public void WithBehaviour_KeepsOwnerAndExpiry()
    {
        var expiry = ExpiresIn2027(new SelectorBehaviour(0));
        var feature = new Feature(Name, FeatureType.Selector, new SelectorBehaviour(1), null, null,
            FeatureSettings.Default, "team", expiry);

        var copy = feature.WithBehaviour(new SelectorBehaviour(2));

        copy.Owner.ShouldBe("team");
        copy.Expiry.ShouldBe(expiry);
    }

    [Fact]
    public void IsEquivalentTo_SameDeclaration_IsTrue()
    {
        var feature = new Feature(Name, FeatureType.Ranged, new RangedBehaviour([10, 90]), "d",
            new RemoteBinding("Http", "k"), FeatureSettings.Default, "o");

        feature.IsEquivalentTo(new Feature(new FeatureName("ApiVersion"), FeatureType.Ranged,
            new RangedBehaviour([10, 90]), "d",
            new RemoteBinding("Http", "k"), FeatureSettings.Default, "o")).ShouldBeTrue();
    }

    [Fact]
    public void IsEquivalentTo_AnyDifference_IsFalse()
    {
        var feature = new Feature(Name, FeatureType.Selector, new SelectorBehaviour(1), "d",
            new RemoteBinding("Http", "k"), FeatureSettings.Default, "o");
        var settings = new FeatureSettings(PollingSettings.Default, HealthCheckSettings.Default, HttpSettings.Default,
            DatabaseSettings.Default, new FallbackSettings(TimeSpan.FromMinutes(1)));

        Feature[] others =
        [
            new(new FeatureName("apiversion"), FeatureType.Selector, new SelectorBehaviour(1), "d",
                new RemoteBinding("Http", "k"), FeatureSettings.Default, "o"),
            new(Name, FeatureType.Ranged, new RangedBehaviour([100]), "d", new RemoteBinding("Http", "k"),
                FeatureSettings.Default, "o"),
            new(Name, FeatureType.Selector, new SelectorBehaviour(2), "d", new RemoteBinding("Http", "k"),
                FeatureSettings.Default, "o"),
            new(Name, FeatureType.Selector, new SelectorBehaviour(1), "other", new RemoteBinding("Http", "k"),
                FeatureSettings.Default, "o"),
            new(Name, FeatureType.Selector, new SelectorBehaviour(1), "d", new RemoteBinding("Http", "k"),
                FeatureSettings.Default, "other"),
            new(Name, FeatureType.Selector, new SelectorBehaviour(1), "d", new RemoteBinding("Http", "k"),
                FeatureSettings.Default, "o", ExpiresIn2027(new SelectorBehaviour(0))),
            new(Name, FeatureType.Selector, new SelectorBehaviour(1), "d", new RemoteBinding("Http", "other"),
                FeatureSettings.Default, "o"),
            new(Name, FeatureType.Selector, new SelectorBehaviour(1), "d", null, FeatureSettings.Default, "o"),
            new(Name, FeatureType.Selector, new SelectorBehaviour(1), "d", new RemoteBinding("Http", "k"), settings,
                "o")
        ];

        others.ShouldAllBe(other => !feature.IsEquivalentTo(other));
        Should.Throw<ArgumentNullException>(() => feature.IsEquivalentTo(null!));
    }
}
