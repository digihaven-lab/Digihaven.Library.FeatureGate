using System.Reflection;
using System.Runtime.CompilerServices;
using NetArchTest.Rules;
using static Digihaven.Library.FeatureGate.ArchitectureTests.LibraryAssemblies;

namespace Digihaven.Library.FeatureGate.ArchitectureTests;

/// <summary>Where types live and what they implement: namespace = project name, driven adapters implement driven ports.</summary>
public class TypePlacementTests
{
    private const string DrivenPorts = Root + ".Application.Ports.Driven";
    private const string DependencyInjectionNamespace = Root + ".DependencyInjection";

    public static TheoryData<string> AssemblyNames()
    {
        return Names(EveryLibraryAssembly);
    }

    public static TheoryData<string> DrivenAdapterNames()
    {
        return Names(DrivenAdapterAssemblies);
    }

    public static TheoryData<string> DrivingAdapterNames()
    {
        return Names(DrivingAdapterAssemblies);
    }

    private static IEnumerable<Type> OwnTypes(Assembly assembly)
    {
        return assembly.GetTypes().Where(t =>
            t.Namespace is not null
            && !t.IsNested
            && t.GetCustomAttribute<CompilerGeneratedAttribute>() is null
            && !t.Namespace.StartsWith("System", StringComparison.Ordinal)
            && !t.Namespace.StartsWith("Microsoft.CodeAnalysis", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(AssemblyNames))]
    public void EveryType_LivesInTheNamespaceOfItsProject(string assembly)
    {
        var misplaced = OwnTypes(ByName(assembly))
            .Where(t => !(t.Namespace == assembly || t.Namespace!.StartsWith(assembly + ".", StringComparison.Ordinal)))
            .Select(t => t.FullName)
            .ToList();

        misplaced.ShouldBeEmpty();
        OwnTypes(ByName(assembly)).ShouldNotBeEmpty();
    }

    [Fact]
    public void NoType_IsDeclaredInAMicrosoftNamespace()
    {
        EveryLibraryAssembly.SelectMany(OwnTypes)
            .Where(t => t.Namespace!.StartsWith("Microsoft", StringComparison.Ordinal))
            .Select(t => t.FullName)
            .ShouldBeEmpty();
    }

    [Fact]
    public void DependencyInjectionEntryPoint_LivesInTheDependencyInjectionNamespaceOfTheMainAssembly()
    {
        AllAssemblies.SelectMany(OwnTypes)
            .Where(t => t.Namespace == DependencyInjectionNamespace)
            .Select(t => $"{Name(t.Assembly)}: {t.Name}")
            .Order()
            .ShouldBe([
                $"{Root}: FeatureGateBuilder",
                $"{Root}: FeatureGateHttpHandlers",
                $"{Root}: FeatureGateServiceCollectionExtensions"
            ]);
    }

    [Theory]
    [MemberData(nameof(DrivenAdapterNames))]
    public void DrivenAdapter_ImplementsADrivenPort(string assembly)
    {
        OwnTypes(ByName(assembly))
            .SelectMany(t => t.GetInterfaces())
            .Where(i => i.Namespace == DrivenPorts)
            .ShouldNotBeEmpty($"{assembly} must implement at least one port of {DrivenPorts}.");
    }

    [Theory]
    [MemberData(nameof(DrivingAdapterNames))]
    public void DrivingAdapter_ImplementsNoDrivenPort_AndCallsTheApplication(string assembly)
    {
        OwnTypes(ByName(assembly)).SelectMany(t => t.GetInterfaces()).Where(i => i.Namespace == DrivenPorts)
            .ShouldBeEmpty();

        Types.InAssembly(ByName(assembly)).That().HaveDependencyOn(Root + ".Application").GetTypes().ShouldNotBeEmpty();
    }

    [Fact]
    public void Domain_TypesDependOnNothingButTheBcl()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot().HaveDependencyOnAny("Microsoft.Extensions", "System.Net.Http", "System.Data",
                Root + ".Application", Root + ".Adapters")
            .GetResult();

        (result.FailingTypeNames ?? []).ShouldBeEmpty();
        Types.InAssembly(DomainAssembly).GetTypes().Count().ShouldBeGreaterThan(10);
    }

    [Fact]
    public void Application_TypesDependOnlyOnTheDomain()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot().HaveDependencyOnAny("Microsoft.Extensions", "System.Net.Http", "System.Data",
                Root + ".Adapters")
            .GetResult();

        (result.FailingTypeNames ?? []).ShouldBeEmpty();
        Types.InAssembly(ApplicationAssembly).That().HaveDependencyOn(Root + ".Domain").GetTypes().ShouldNotBeEmpty();
    }
}
