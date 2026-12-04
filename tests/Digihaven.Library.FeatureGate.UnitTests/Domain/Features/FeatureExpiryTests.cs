using Digihaven.Library.FeatureGate.Domain.Behaviours;
using Digihaven.Library.FeatureGate.Domain.Features;
using Digihaven.Library.FeatureGate.Domain.Scheduling;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Features;

public class FeatureExpiryTests
{
    private static readonly UtcInstant ExpiresOn = UtcInstant.Parse("2027-01-01T00:00:00Z", "ExpiresOn");

    [Theory]
    [InlineData("2026-12-31T23:59:59Z", false)]
    [InlineData("2027-01-01T00:00:00Z", true)] // ExpiresOn is the first expired instant
    [InlineData("2027-06-01T00:00:00Z", true)]
    public void IsExpiredAt_ComparesWithExpiresOn(string instant, bool expected)
    {
        var expiry = new FeatureExpiry(ExpiresOn, new BooleanBehaviour(false));

        expiry.IsExpiredAt(UtcInstant.Parse(instant, "test").Value).ShouldBe(expected);
        expiry.ExpiresOn.ShouldBe(ExpiresOn);
        expiry.ExpiredBehaviour.ShouldBe(new BooleanBehaviour(false));
    }

    [Fact]
    public void Constructor_NullArguments_Throw()
    {
        Should.Throw<ArgumentNullException>(() => new FeatureExpiry(null!, new BooleanBehaviour(false)));
        Should.Throw<ArgumentNullException>(() => new FeatureExpiry(ExpiresOn, null!));
    }
}
