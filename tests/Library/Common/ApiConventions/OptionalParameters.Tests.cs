using System.Reflection;
using System.Runtime.CompilerServices;

namespace Utilities;

/// <summary>
/// Within an overload family, only one overload declares optional parameters. A
/// shorter overload kept for compatibility requires its parameters and calls the
/// longer one, so an omitted argument has one meaning for every caller.
/// </summary>
[TestClass]
public class OptionalParametersTests
{
    // families whose overloads are alternative forms, not a shorter and a longer one
    private static readonly Dictionary<string, string> Exceptions = new() {
        ["Fractal.ToFractal(IReadOnlyList<IBar>)"] = "windowSpan form for equal spans",
        ["Fractal.ToFractalList(IReadOnlyList<IBar>)"] = "windowSpan form for equal spans",
        ["Fractal.ToFractalHub(IBarProvider<IBar>)"] = "windowSpan form for equal spans",
        ["FractalList..ctor"] = "windowSpan form for equal spans",
        ["Bars.ToBarAggregatorHub(IBarProvider<IBar>)"] = "BarInterval and TimeSpan forms",
        ["BarAggregatorHub..ctor"] = "BarInterval and TimeSpan forms",
        ["TradeTicks.ToTradeTickAggregatorHub(IStreamObservable<ITradeTick>)"] = "BarInterval and TimeSpan forms",
        ["TradeTickAggregatorHub..ctor"] = "BarInterval and TimeSpan forms",
        ["StringOutExtensions.ToConsole(IEnumerable<T>)"] = "row selection forms",
        ["StringOutExtensions.ToStringOut(IEnumerable<T>)"] = "row selection forms",
        ["StringOutExtensions.ToStringOut(IReadOnlyList<T>)"] = "row selection forms"
    };

    private static readonly Dictionary<string, MethodBase[]> Families = typeof(BufferList<>).Assembly
        .GetExportedTypes()
        .SelectMany(static t => t
            .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(static m => !m.IsSpecialName)
            .Cast<MethodBase>()
            .Concat(t.GetConstructors()))
        .Where(static m => m.GetCustomAttribute<ObsoleteAttribute>() is null)
        .GroupBy(FamilyOf)
        .Where(static g => g.Count() > 1)
        .ToDictionary(static g => g.Key, static g => g.ToArray());

    [TestMethod]
    public void OverloadFamilies_OptionalParameters_DeclaredOnOneOverload()
    {
        List<string> violations = Families
            .Where(static f => !Exceptions.ContainsKey(f.Key)
                            && f.Value.Count(static m => m.GetParameters().Any(static p => p.IsOptional)) > 1)
            .Select(static f => f.Key)
            .ToList();

        violations.Should().BeEmpty();
    }

    [TestMethod]
    public void Exceptions_EachNamedFamily_StillDeclaresOptionalParametersOnSeveralOverloads()
    {
        Families.Should().ContainKey("Stoch.ToStoch(IReadOnlyList<IBar>)");

        foreach (string family in Exceptions.Keys)
        {
            Families.Should().ContainKey(family);
            Families[family]
                .Count(static m => m.GetParameters().Any(static p => p.IsOptional))
                .Should().BeGreaterThan(1, family);
        }
    }

    private static string FamilyOf(MethodBase method)
    {
        string type = method.DeclaringType.Name;

        if (method.IsConstructor)
        {
            return $"{type}..ctor";
        }

        // extension methods on different receivers are separate families
        return method.IsDefined(typeof(ExtensionAttribute))
            ? $"{type}.{method.Name}({TypeName(method.GetParameters()[0].ParameterType)})"
            : $"{type}.{method.Name}";
    }

    private static string TypeName(Type type)
        => type.IsGenericType
            ? $"{type.Name[..type.Name.IndexOf('`', StringComparison.Ordinal)]}<{string.Join(",", type.GetGenericArguments().Select(TypeName))}>"
            : type.Name;
}
