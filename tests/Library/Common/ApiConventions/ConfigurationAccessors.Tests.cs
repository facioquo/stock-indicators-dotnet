using System.Reflection;

namespace Utilities;

/// <summary>
/// A buffer list or stream hub takes its configuration through its constructor only.
/// A public or protected <c>init</c> or <c>set</c> accessor on a property that a
/// constructor parameter sets would let an object initializer overwrite the value
/// after the constructor validated it and sized state from it.
/// </summary>
[TestClass]
public class ConfigurationAccessorsTests
{
    // VWMA converts with the open pull request that changes VwmaList and VwmaHub (#2472)
    private static readonly HashSet<string> Pending = ["VwmaList", "VwmaHub"];

    private static readonly Type[] ListsAndHubs = typeof(BufferList<>).Assembly
        .GetExportedTypes()
        .Where(static t => t is { IsClass: true, IsAbstract: false }
                        && (DerivesFrom(t, typeof(BufferList<>)) || DerivesFrom(t, typeof(StreamHub<,>))))
        .OrderBy(static t => t.Name, StringComparer.Ordinal)
        .ToArray();

    [TestMethod]
    public void ListsAndHubs_Discovered_IncludeBothStyles()
    {
        ListsAndHubs.Should().Contain(static t => DerivesFrom(t, typeof(BufferList<>)));
        ListsAndHubs.Should().Contain(static t => DerivesFrom(t, typeof(StreamHub<,>)));
        ListsAndHubs.Should().Contain([typeof(SmaList), typeof(SmaHub), typeof(SmiList), typeof(StarcBandsHub)]);
    }

    [TestMethod]
    public void ConstructorParameters_OnListsAndHubs_HaveNoPublicSetter()
    {
        List<string> violations = [];

        foreach (Type type in ListsAndHubs.Where(static t => !Pending.Contains(t.Name)))
        {
            HashSet<string> parameterNames = type
                .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .SelectMany(static c => c.GetParameters())
                .Select(static p => p.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                MethodInfo setter = property.SetMethod;

                if (setter is not null
                    && (setter.IsPublic || setter.IsFamily || setter.IsFamilyOrAssembly)
                    && parameterNames.Contains(property.Name))
                {
                    violations.Add($"{type.Name}.{property.Name}");
                }
            }
        }

        violations.Should().BeEmpty();
    }

    [TestMethod]
    public void ParameterInterfaces_Properties_AreGetOnly()
    {
        Type[] interfaces = ListsAndHubs
            .SelectMany(static t => t.GetInterfaces())
            .Where(static i => i.IsPublic && i.Namespace == typeof(ISmi).Namespace)
            .Distinct()
            .ToArray();

        interfaces.Should().Contain([typeof(ISmi), typeof(IStarcBands)]);

        interfaces
            .SelectMany(static i => i.GetProperties().Select(p => (i, p)))
            .Where(static x => x.p.SetMethod is not null)
            .Select(static x => $"{x.i.Name}.{x.p.Name}")
            .Should().BeEmpty();
    }

    private static bool DerivesFrom(Type type, Type openGeneric)
    {
        for (Type t = type.BaseType; t is not null; t = t.BaseType)
        {
            if (t.IsGenericType && t.GetGenericTypeDefinition() == openGeneric)
            {
                return true;
            }
        }

        return false;
    }
}
