using Digihaven.Library.FeatureGate.Domain.Remote;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Remote;

public class BuiltInSourcesTests
{
    [Fact]
    public void Names_AreTheRemoteSourceValuesOfTheBuiltInProviders()
    {
        BuiltInSources.Http.ShouldBe("Http");
        BuiltInSources.Database.ShouldBe("Database");
    }
}
