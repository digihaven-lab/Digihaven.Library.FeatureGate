using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Exceptions;

public class InvalidFeatureDefinitionExceptionTests
{
    [Fact]
    public void Constructor_WithSingleMessage_ExposesItAsOnlyError()
    {
        var exception = new InvalidFeatureDefinitionException("bad value");

        exception.Message.ShouldBe("bad value");
        exception.Errors.ShouldBe(["bad value"]);
        exception.ShouldBeAssignableTo<FeatureGateException>();
    }

    [Fact]
    public void Constructor_WithSeveralErrors_ListsEveryErrorInMessage()
    {
        var exception = new InvalidFeatureDefinitionException(["first", "second"]);

        exception.Errors.ShouldBe(["first", "second"]);
        exception.Message.ShouldContain("Invalid FeatureGate configuration:");
        exception.Message.ShouldContain(" - first");
        exception.Message.ShouldContain(" - second");
    }

    [Fact]
    public void Constructor_WithNullErrors_Throws()
    {
        Should.Throw<ArgumentNullException>(() => new InvalidFeatureDefinitionException((IReadOnlyList<string>)null!));
    }
}
