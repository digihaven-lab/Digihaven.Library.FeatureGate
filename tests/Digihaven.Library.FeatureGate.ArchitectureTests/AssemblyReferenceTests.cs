using static Digihaven.Library.FeatureGate.ArchitectureTests.LibraryAssemblies;

namespace Digihaven.Library.FeatureGate.ArchitectureTests;

/// <summary>
///     The dependency graph between projects, read from the assemblies' real references:
///     Domain &lt;- Application &lt;- adapters (driving and driven, independent from each other) &lt;- main (composition
///     root).
/// </summary>
public class AssemblyReferenceTests
{
    private static readonly string[] FrameworkPrefixes = ["Microsoft.", "System.Net.Http", "System.Data"];

    public static TheoryData<string> AdapterNames()
    {
        return Names(AdapterAssemblies);
    }

    public static TheoryData<string> NonMainNames()
    {
        return Names(AllAssemblies.Where(a => a != MainAssembly));
    }

    public static TheoryData<string> ExtensionNames()
    {
        return Names(ExtensionAssemblies);
    }

    [Fact]
    public void Domain_ReferencesNoProjectAndNoFrameworkPackage()
    {
        FeatureGateReferences(DomainAssembly).ShouldBeEmpty();
        References(DomainAssembly).Where(r => FrameworkPrefixes.Any(p => r.StartsWith(p, StringComparison.Ordinal)))
            .ShouldBeEmpty();
    }

    [Fact]
    public void Application_ReferencesOnlyDomain()
    {
        FeatureGateReferences(ApplicationAssembly).ShouldBe([Name(DomainAssembly)]);
        References(ApplicationAssembly)
            .Where(r => FrameworkPrefixes.Any(p => r.StartsWith(p, StringComparison.Ordinal))).ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(AdapterNames))]
    public void Adapter_ReferencesApplication_AndNoOtherAdapter(string adapter)
    {
        var references = FeatureGateReferences(ByName(adapter));

        references.ShouldContain(Name(ApplicationAssembly));
        references.ShouldBeSubsetOf([Name(DomainAssembly), Name(ApplicationAssembly)]);
    }

    [Theory]
    [MemberData(nameof(NonMainNames))]
    public void OnlyTheMainAssembly_ReferencesAdapters(string assembly)
    {
        FeatureGateReferences(ByName(assembly)).Intersect(AdapterAssemblies.Select(Name)).ShouldBeEmpty();
    }

    [Fact]
    public void Main_IsTheCompositionRoot_AndReferencesEveryOtherAssembly()
    {
        FeatureGateReferences(MainAssembly)
            .ShouldBe([.. AllAssemblies.Where(a => a != MainAssembly).Select(Name).Order()]);
    }

    [Theory]
    [MemberData(nameof(NonMainNames))]
    public void SystemData_IsReferencedOnlyByTheDatabaseAdapter(string assembly)
    {
        var referencesSystemData =
            References(ByName(assembly)).Any(r => r.StartsWith("System.Data", StringComparison.Ordinal));

        referencesSystemData.ShouldBe(assembly == $"{Root}.Adapters.Driven.Database");
    }

    [Theory]
    [MemberData(nameof(NonMainNames))]
    public void SystemNetHttp_IsReferencedOnlyByTheHttpAdapter(string assembly)
    {
        var referencesHttp = References(ByName(assembly)).Contains("System.Net.Http");

        referencesHttp.ShouldBe(assembly == $"{Root}.Adapters.Driven.Http");
    }

    [Theory]
    [MemberData(nameof(ExtensionNames))]
    public void Extension_ReferencesOnlyTheMainPackageAssemblies_AndNoAdapter(string extension)
    {
        FeatureGateReferences(ByName(extension))
            .ShouldBeSubsetOf([Name(DomainAssembly), Name(ApplicationAssembly), Name(MainAssembly)]);
        FeatureGateReferences(ByName(extension)).ShouldContain(Name(ApplicationAssembly));
    }

    [Fact]
    public void NoAssemblyOfTheMainPackage_ReferencesAnExtension()
    {
        AllAssemblies.SelectMany(FeatureGateReferences).Intersect(ExtensionAssemblies.Select(Name)).ShouldBeEmpty();
    }

    [Fact]
    public void Assemblies_AreOnePerProject()
    {
        EveryLibraryAssembly.Select(Name).ShouldBeUnique();
        AllAssemblies.Count.ShouldBe(11);
        DrivingAdapterAssemblies.Count.ShouldBe(2);
        DrivenAdapterAssemblies.Count.ShouldBe(6);
    }
}
