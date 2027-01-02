using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace FacioQuo.Stock.Indicators.Guidance;

/// <summary>Writes a loaded method's declaration the way C# source spells it.</summary>
internal static class CSharpSignature
{
    private static readonly Dictionary<string, string> Keywords = new(StringComparer.Ordinal) {
        ["System.Boolean"] = "bool",
        ["System.Byte"] = "byte",
        ["System.Char"] = "char",
        ["System.Decimal"] = "decimal",
        ["System.Double"] = "double",
        ["System.Int16"] = "short",
        ["System.Int32"] = "int",
        ["System.Int64"] = "long",
        ["System.Object"] = "object",
        ["System.Single"] = "float",
        ["System.String"] = "string",
        ["System.Void"] = "void",
    };

    internal static string Write(MethodInfo method)
    {
        NullabilityInfoContext nullability = new();
        bool extension = method.IsDefined(typeof(ExtensionAttribute), inherit: false);

        string generics = method.IsGenericMethodDefinition
            ? $"<{string.Join(", ", method.GetGenericArguments().Select(static a => a.Name))}>"
            : string.Empty;

        IEnumerable<string> parameters = method.GetParameters().Select((p, i) =>
            $"{(i == 0 && extension ? "this " : string.Empty)}{Name(p.ParameterType, nullability.Create(p))} {p.Name}{Default(p)}");

        string constraints = string.Concat(method.IsGenericMethodDefinition
            ? method.GetGenericArguments()
                .Where(static a => a.GetGenericParameterConstraints().Length > 0)
                .Select(static a => $" where {a.Name} : {string.Join(", ", a.GetGenericParameterConstraints().Select(static c => Name(c, null)))}")
            : []);

        return $"{Name(method.ReturnType, nullability.Create(method.ReturnParameter))} {method.Name}{generics}({string.Join(", ", parameters)}){constraints}";
    }

    private static string Name(Type type, NullabilityInfo? nullability)
    {
        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            return $"{Name(underlying, null)}?";
        }

        string suffix = nullability is { ReadState: NullabilityState.Nullable } && !type.IsValueType ? "?" : string.Empty;

        if (type.IsArray && type.GetElementType() is { } element)
        {
            return $"{Name(element, nullability?.ElementType)}[]{suffix}";
        }

        if (type.IsGenericParameter)
        {
            return type.Name + suffix;
        }

        if (type.IsGenericType)
        {
            Type[] arguments = type.GetGenericArguments();
            string name = type.Name[..type.Name.IndexOf('`', StringComparison.Ordinal)];
            IEnumerable<string> names = arguments.Select((a, i) =>
                Name(a, nullability is not null && i < nullability.GenericTypeArguments.Length ? nullability.GenericTypeArguments[i] : null));
            return $"{name}<{string.Join(", ", names)}>{suffix}";
        }

        return (type.FullName is { } full && Keywords.TryGetValue(full, out string? keyword) ? keyword : type.Name) + suffix;
    }

    private static string Default(ParameterInfo parameter)
    {
        if (!parameter.HasDefaultValue)
        {
            return string.Empty;
        }

        object? value = parameter.RawDefaultValue;
        Type type = Nullable.GetUnderlyingType(parameter.ParameterType) ?? parameter.ParameterType;

        return value switch {
            null => " = null",
            bool b => b ? " = true" : " = false",
            string s => $" = \"{s}\"",
            _ when type.IsEnum => $" = {type.Name}.{Enum.GetName(type, value) ?? value.ToString()}",
            IFormattable f => $" = {f.ToString(null, CultureInfo.InvariantCulture)}",
            _ => $" = {value}",
        };
    }
}
