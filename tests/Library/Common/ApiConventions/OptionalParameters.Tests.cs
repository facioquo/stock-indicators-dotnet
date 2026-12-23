using System.Reflection;
using System.Runtime.CompilerServices;

namespace Utilities;

/// <summary>
/// Within an overload family, only one of the overloads a call can bind to declares
/// optional parameters. A shorter overload kept for compatibility requires its
/// parameters and calls the longer one, so an omitted argument has one meaning for
/// every caller. Alternative forms that no call can bind to together, such as
/// <c>windowSpan</c> beside <c>leftSpan</c> and <c>rightSpan</c>, may each declare
/// their own. No default is unreachable: when siblings take every prefix a call
/// could stop at, those siblings bind every call that omits the last parameter.
/// </summary>
[TestClass]
public class OptionalParametersTests
{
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
    public void OverloadFamilies_OptionalParameters_DeclaredOnOneCompetingOverload()
    {
        List<string> violations = [];

        foreach ((string family, MethodBase[] overloads) in Families)
        {
            ParameterInfo[][] optional = overloads
                .Select(Arguments)
                .Where(static a => a.Any(static p => p.IsOptional))
                .ToArray();

            for (int i = 0; i < optional.Length; i++)
            {
                for (int j = i + 1; j < optional.Length; j++)
                {
                    if (ShareACall(optional[i], optional[j]))
                    {
                        violations.Add(family);
                    }
                }
            }
        }

        violations.Distinct().Should().BeEmpty();
    }

    [TestMethod]
    public void OverloadFamilies_OptionalParameters_HaveReachableDefaults()
    {
        List<string> violations = [];

        foreach ((string family, MethodBase[] overloads) in Families)
        {
            foreach (MethodBase overload in overloads)
            {
                ParameterInfo[] parameters = Arguments(overload);
                int first = Array.FindIndex(parameters, static p => p.IsOptional);

                if (first < 0)
                {
                    continue;
                }

                // a call that omits the last parameter supplies a prefix of the others, and
                // C# prefers a sibling taking exactly that prefix over filling in defaults
                ParameterInfo[][] siblings = overloads
                    .Where(m => m != overload)
                    .Select(Arguments)
                    .ToArray();

                bool unreachable = Enumerable.Range(first, parameters.Length - first)
                    .All(count => siblings.Any(s => s.Length == count
                        && Enumerable.Range(0, count).All(i => SameType(s[i].ParameterType, parameters[i].ParameterType))));

                if (unreachable)
                {
                    violations.Add($"{family}: '{parameters[^1].Name}'");
                }
            }
        }

        violations.Should().BeEmpty(
            "a default no call can reach misleads callers and reflection-driven tooling alike; "
          + "make the parameter required instead");
    }

    // true when some positional argument count binds to both overloads
    private static bool ShareACall(ParameterInfo[] a, ParameterInfo[] b)
    {
        int lowest = Math.Max(a.Count(static p => !p.IsOptional), b.Count(static p => !p.IsOptional));
        int highest = Math.Min(a.Length, b.Length);

        for (int count = lowest; count <= highest; count++)
        {
            if (Enumerable.Range(0, count).All(k => SameType(a[k].ParameterType, b[k].ParameterType)))
            {
                return true;
            }
        }

        return false;
    }

    // each generic method has its own T, so match generic parameters by position
    private static bool SameType(Type a, Type b)
    {
        if (a.IsGenericParameter || b.IsGenericParameter)
        {
            return a.IsGenericParameter && b.IsGenericParameter
                && a.GenericParameterPosition == b.GenericParameterPosition
                && (a.DeclaringMethod is null) == (b.DeclaringMethod is null);
        }

        if (a.HasElementType || b.HasElementType)
        {
            return a.GetElementType() is Type aElement && b.GetElementType() is Type bElement
                && a.IsArray == b.IsArray && a.IsByRef == b.IsByRef
                && SameType(aElement, bElement);
        }

        if (a.IsGenericType && b.IsGenericType && a.ContainsGenericParameters)
        {
            Type[] x = a.GetGenericArguments();
            Type[] y = b.GetGenericArguments();

            return a.GetGenericTypeDefinition() == b.GetGenericTypeDefinition()
                && x.Length == y.Length
                && x.Zip(y).All(static p => SameType(p.First, p.Second));
        }

        return a == b;
    }

    private static ParameterInfo[] Arguments(MethodBase method)
    {
        ParameterInfo[] parameters = method.GetParameters();

        return method.IsDefined(typeof(ExtensionAttribute)) ? parameters[1..] : parameters;
    }

    private static string FamilyOf(MethodBase method)
    {
        string? type = method.DeclaringType?.Name;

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
