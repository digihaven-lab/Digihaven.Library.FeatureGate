using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Features;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Features;

public class FeatureNameTests
{
    [Fact]
    public void Constructor_TrimsValue()
    {
        var name = new FeatureName("  Checkout ");

        name.Value.ShouldBe("Checkout");
        name.ToString().ShouldBe("Checkout");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_Empty_Throws(string? value)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new FeatureName(value));
    }

    [Fact]
    public void Equals_IsCaseInsensitive()
    {
        var a = new FeatureName("Checkout");
        var b = new FeatureName("CHECKOUT");

        a.Equals(b).ShouldBeTrue();
        a.Equals((object)b).ShouldBeTrue();
        a.GetHashCode().ShouldBe(b.GetHashCode());
    }

    [Fact]
    public void Equals_DifferentNameOrNullOrOtherType_IsFalse()
    {
        var name = new FeatureName("Checkout");

        name.Equals(new FeatureName("Search")).ShouldBeFalse();
        name.Equals(null).ShouldBeFalse();
        name.Equals("Checkout").ShouldBeFalse();
    }
}
