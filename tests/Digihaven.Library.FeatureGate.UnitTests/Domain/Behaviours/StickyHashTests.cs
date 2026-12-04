using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Behaviours;

public class StickyHashTests
{
    [Fact]
    public void Roll_IsPinned_SoKeysNeverMoveBetweenVersions()
    {
        // Reference value computed independently: SHA-256("betaui:alice"), first 8 bytes big-endian, top 53 bits / 2^53.
        StickyHash.Roll(new FeatureName("BetaUi"), "alice").ShouldBe(0.32031561890602334);
    }

    [Fact]
    public void Roll_FeatureNameIsCaseInsensitive_KeyIsCaseSensitive()
    {
        var roll = StickyHash.Roll(new FeatureName("BetaUi"), "alice");

        StickyHash.Roll(new FeatureName("betaui"), "alice").ShouldBe(roll);
        StickyHash.Roll(new FeatureName("BetaUi"), "Alice").ShouldBe(0.7381462682057537);
    }

    [Fact]
    public void Roll_DependsOnTheFeature()
    {
        StickyHash.Roll(new FeatureName("Other"), "alice")
            .ShouldNotBe(StickyHash.Roll(new FeatureName("BetaUi"), "alice"));
    }

    [Fact]
    public void Roll_LongKey_IsHashedToo()
    {
        var key = new string('k', 1_000); // above the stack buffer

        var roll = StickyHash.Roll(new FeatureName("BetaUi"), key);

        roll.ShouldBeInRange(0, 1);
        roll.ShouldNotBe(1.0);
        StickyHash.Roll(new FeatureName("BetaUi"), key).ShouldBe(roll);
    }

    [Fact]
    public void Roll_IsUniformOverManyKeys()
    {
        const int Keys = 20_000;
        var feature = new FeatureName("Rollout");

        var rolls = Enumerable.Range(0, Keys).Select(i => StickyHash.Roll(feature, $"user-{i}")).ToList();

        rolls.ShouldAllBe(r => r >= 0 && r < 1);
        ((double)rolls.Count(r => r < 0.25) / Keys).ShouldBe(0.25, 0.015);
        ((double)rolls.Count(r => r < 0.50) / Keys).ShouldBe(0.50, 0.015);
        ((double)rolls.Count(r => r < 0.75) / Keys).ShouldBe(0.75, 0.015);
    }

    [Fact]
    public void Roll_NullArguments_Throw()
    {
        Should.Throw<ArgumentNullException>(() => StickyHash.Roll(null!, "alice"));
        Should.Throw<ArgumentNullException>(() => StickyHash.Roll(new FeatureName("BetaUi"), null!));
    }
}
