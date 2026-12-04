using Digihaven.Library.FeatureGate.Adapters.Driven.Http;
using Digihaven.Library.FeatureGate.Domain.Exceptions;

namespace Digihaven.Library.FeatureGate.UnitTests.Adapters.Driven.Http;

public class FeatureGateHttpClientsTests
{
    private readonly FeatureGateHttpClients _clients = new();

    [Fact]
    public void FactoryName_Null_IsTheDefaultClient()
    {
        _clients.FactoryName(null).ShouldBe("Digihaven.Library.FeatureGate");
    }

    [Fact]
    public void DeclareOwned_ReturnsThePrefixedName_AndIsResolvedCaseInsensitively()
    {
        _clients.DeclareOwned(" Partner ").ShouldBe("Digihaven.Library.FeatureGate:Partner");

        _clients.FactoryName("PARTNER").ShouldBe("Digihaven.Library.FeatureGate:Partner");
        _clients.Names.ShouldBe(["Partner"]);
    }

    [Fact]
    public void DeclareShared_IsResolvedToTheNameAsDeclared()
    {
        _clients.DeclareShared("Payments");
        _clients.DeclareShared("payments");

        _clients.FactoryName("PAYMENTS").ShouldBe("Payments");
        _clients.Names.ShouldBe(["Payments"]);
    }

    [Fact]
    public void DeclareOwned_Twice_Throws()
    {
        _clients.DeclareOwned("Partner");

        Should.Throw<InvalidOperationException>(() => _clients.DeclareOwned("partner"))
            .Message.ShouldBe(
                "HTTP client 'partner' is already declared: declare all its handlers in a single AddHttpClient call.");
    }

    [Fact]
    public void OwnedAndShared_SameName_Throw()
    {
        _clients.DeclareOwned("Partner");
        _clients.DeclareShared("Payments");

        Should.Throw<InvalidOperationException>(() => _clients.DeclareShared("Partner")).Message
            .ShouldContain("already declared with AddHttpClient");
        Should.Throw<InvalidOperationException>(() => _clients.DeclareOwned("Payments")).Message
            .ShouldContain("already declared with UseExistingHttpClient");
    }

    [Fact]
    public void DeclareDefault_Twice_Throws()
    {
        _clients.IsDefaultDeclared.ShouldBeFalse();
        _clients.DeclareDefault();
        _clients.IsDefaultDeclared.ShouldBeTrue();

        Should.Throw<InvalidOperationException>(_clients.DeclareDefault).Message
            .ShouldContain("default HTTP client is already declared");
    }

    [Fact]
    public void FactoryName_UndeclaredClient_Throws()
    {
        Should.Throw<FeatureGateException>(() => _clients.FactoryName("Partner"))
            .Message.ShouldContain("AddHttpClient(\"Partner\", ...) or .UseExistingHttpClient(\"Partner\")");
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void Declare_EmptyName_Throws(string? name)
    {
        Should.Throw<ArgumentException>(() => _clients.DeclareOwned(name!));
        Should.Throw<ArgumentException>(() => _clients.DeclareShared(name!));
    }
}
