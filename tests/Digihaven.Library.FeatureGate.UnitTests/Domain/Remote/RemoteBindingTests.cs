using Digihaven.Library.FeatureGate.Domain.Exceptions;
using Digihaven.Library.FeatureGate.Domain.Remote;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Remote;

public class RemoteBindingTests
{
    [Fact]
    public void Constructor_TrimsSourceAndKey()
    {
        var binding = new RemoteBinding(" Http ", " search-version ");

        binding.Source.ShouldBe("Http");
        binding.Key.ShouldBe("search-version");
    }

    [Theory]
    [InlineData(null, "key", "'Remote:Source' is required")]
    [InlineData(" ", "key", "'Remote:Source' is required")]
    [InlineData("Http", null, "'Remote:Key' is required")]
    [InlineData("Http", "", "'Remote:Key' is required")]
    public void Constructor_MissingPart_Throws(string? source, string? key, string expected)
    {
        Should.Throw<InvalidFeatureDefinitionException>(() => new RemoteBinding(source, key)).Message
            .ShouldContain(expected);
    }
}
