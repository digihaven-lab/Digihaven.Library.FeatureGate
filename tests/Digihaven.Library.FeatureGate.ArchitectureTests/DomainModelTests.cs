using System.Reflection;
using System.Runtime.CompilerServices;

namespace Digihaven.Library.FeatureGate.ArchitectureTests;

public class DomainModelTests
{
    private static readonly Assembly Library = LibraryAssemblies.DomainAssembly;

    /// <summary>Value objects and aggregates of the domain (exceptions, interfaces, enums and static helpers excluded).</summary>
    public static TheoryData<Type> DomainModelTypes()
    {
        var data = new TheoryData<Type>();
        foreach (var type in Library.GetTypes().Where(IsDomainModel).OrderBy(t => t.FullName))
        {
            data.Add(type);
        }

        return data;
    }

    private static bool IsDomainModel(Type type)
    {
        return type.Namespace?.StartsWith("Digihaven.Library.FeatureGate.Domain", StringComparison.Ordinal) == true
               && type is { IsClass: true, IsNested: false }
               && !(type.IsAbstract && type.IsSealed) // static classes
               && !typeof(Exception).IsAssignableFrom(type)
               && type.GetCustomAttribute<CompilerGeneratedAttribute>() is null;
    }

    [Fact]
    public void DomainModel_IsNotEmpty()
    {
        DomainModelTypes().Count.ShouldBeGreaterThan(10);
    }

    [Theory]
    [MemberData(nameof(DomainModelTypes))]
    public void DomainModel_IsSealed(Type type)
    {
        type.IsSealed.ShouldBeTrue($"{type.FullName} must be sealed.");
    }

    [Theory]
    [MemberData(nameof(DomainModelTypes))]
    public void DomainModel_HasNoSetter(Type type)
    {
        var withSetter = type
            .GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic |
                           BindingFlags.DeclaredOnly)
            .Where(p => p.SetMethod is not null)
            .Select(p => p.Name)
            .ToList();

        withSetter.ShouldBeEmpty($"{type.FullName} must be immutable (no set or init accessor).");
    }

    [Theory]
    [MemberData(nameof(DomainModelTypes))]
    public void DomainModel_HasOnlyReadOnlyFields(Type type)
    {
        var mutableFields = type
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(f => !f.IsInitOnly)
            .Select(f => f.Name)
            .ToList();

        mutableFields.ShouldBeEmpty($"{type.FullName} must be immutable (readonly fields only).");
    }
}
