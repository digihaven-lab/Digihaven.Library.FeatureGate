using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.UnitTests.Domain.Exceptions;

public class FeatureGateExceptionTests
{
    [Fact]
    public void Constructor_WithMessage_KeepsMessage()
    {
        var exception = new FeatureGateException("boom");

        exception.Message.ShouldBe("boom");
        exception.InnerException.ShouldBeNull();
    }

    [Fact]
    public void Constructor_WithInnerException_KeepsBoth()
    {
        var inner = new InvalidOperationException("inner");

        var exception = new FeatureGateException("boom", inner);

        exception.Message.ShouldBe("boom");
        exception.InnerException.ShouldBeSameAs(inner);
    }
}
