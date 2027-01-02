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

    /// <summary>A public or protected member's declaration, or <see langword="null"/> for one a consumer's code can't name.</summary>
    /// <param name="member">The member, as its declaring type lists it.</param>
    internal static string? WriteAccessible(MemberInfo member) => member switch {
        MethodInfo method when (!method.IsSpecialName || method.Name.StartsWith("op_", StringComparison.Ordinal)) && method.GetBaseDefinition().DeclaringType == method.DeclaringType
            => Access(method) + Write(method),
        ConstructorInfo { IsStatic: false } constructor => Access(constructor) + Write(constructor),
        PropertyInfo property => WriteAccessible(property),
        FieldInfo { IsSpecialName: false } field when Visible(field) => Write(field),
        EventInfo { AddMethod: { } add, EventHandlerType: { } handler } => $"{Access(add)}event {Name(handler, null)} {member.Name}",
        _ => null,
    } is { } signature && !signature.StartsWith(Hidden, StringComparison.Ordinal) ? signature : null;

    internal static string Write(MethodInfo method)
    {
        NullabilityInfoContext nullability = new();
        bool extension = method.IsDefined(typeof(ExtensionAttribute), inherit: false);

        string generics = method.IsGenericMethodDefinition
            ? $"<{string.Join(", ", method.GetGenericArguments().Select(static a => a.Name))}>"
            : string.Empty;

        string constraints = string.Concat(method.IsGenericMethodDefinition
            ? method.GetGenericArguments()
                .Where(static a => a.GetGenericParameterConstraints().Length > 0)
                .Select(static a => $" where {a.Name} : {string.Join(", ", a.GetGenericParameterConstraints().Select(static c => Name(c, null)))}")
            : []);

        return $"{Name(method.ReturnType, nullability.Create(method.ReturnParameter))} {method.Name}{generics}({Parameters(method, nullability, extension)}){constraints}";
    }

    internal static string Write(ConstructorInfo constructor) =>
        $"new {(constructor.DeclaringType is { } type ? Name(type, null) : string.Empty)}({Parameters(constructor, new NullabilityInfoContext(), extension: false)})";

    /// <summary>
    /// The modifiers of <paramref name="member"/> that code using or deriving from it depends on, such as <c>static </c> or
    /// <c>abstract </c>, or an empty string.
    /// </summary>
    /// <param name="member">The member, as its declaring type lists it.</param>
    internal static string Modifiers(MemberInfo member)
    {
        MethodInfo? method = member switch {
            MethodInfo m => m,
            PropertyInfo p => p.GetMethod ?? p.SetMethod,
            EventInfo e => e.AddMethod,
            _ => null,
        };
        string required = member.IsDefined(typeof(RequiredMemberAttribute), inherit: false) ? "required " : string.Empty;

        return required + (method switch {
            { IsStatic: true } => "static ",
            { IsAbstract: true } => "abstract ",
            { IsVirtual: true, IsFinal: false, DeclaringType.IsSealed: false } => "virtual ",
            _ => string.Empty,
        });
    }

    /// <summary>A type's name as C# writes it, with its type arguments.</summary>
    /// <param name="type">The type.</param>
    internal static string TypeName(Type type) => Name(type, null);

    /// <summary>What a type is declared as, with the modifier that limits its use, such as <c>sealed class</c>.</summary>
    /// <param name="type">The type.</param>
    internal static string Kind(Type type) => type switch {
        { IsInterface: true } => "interface",
        { IsEnum: true } => "enum",
        { IsValueType: true } => "struct",
        { IsAbstract: true, IsSealed: true } => "static class",
        { IsAbstract: true } => "abstract class",
        { IsSealed: true } => "sealed class",
        _ => "class",
    };

    private static string WriteAccessible(PropertyInfo property)
    {
        string get = Access(property.GetMethod);
        string set = Access(property.SetMethod);

        if (get == Hidden && set == Hidden)
        {
            return Hidden;
        }

        // The property has its widest accessor's access, and a narrower accessor states its own.
        string access = get.Length == 0 || set.Length == 0 ? string.Empty : Protected;
        string getter = get == Hidden ? string.Empty : Narrower(get) + "get; ";
        string setter = set == Hidden ? string.Empty : Narrower(set) + (property.SetMethod is { } method && IsInit(method) ? "init; " : "set; ");
        string name = property.GetIndexParameters() is { Length: > 0 } index
            ? $"this[{string.Join(", ", index.Select(static p => $"{Name(p.ParameterType, null)} {p.Name}"))}]"
            : property.Name;
        return $"{access}{Name(property.PropertyType, new NullabilityInfoContext().Create(property))} {name} {{ {getter}{setter}}}";

        string Narrower(string accessor) => accessor == access ? string.Empty : accessor;
    }

    // An enum value or constant carries its value, because code compiled against it does too.
    private static string Write(FieldInfo field)
    {
        string value = field.IsLiteral ? " = " + Convert.ToString(field.GetRawConstantValue(), CultureInfo.InvariantCulture) : string.Empty;

        if (field.DeclaringType is { IsEnum: true })
        {
            return field.Name + value;
        }

        string access = field.IsPublic ? string.Empty : Protected;
        string kind = field.IsLiteral ? "const " : field.IsStatic ? "static " : string.Empty;
        string readOnly = field.IsInitOnly ? "readonly " : string.Empty;
        return $"{access}{kind}{readOnly}{Name(field.FieldType, new NullabilityInfoContext().Create(field))} {field.Name}{value}";
    }

    private const string Protected = "protected ";

    // Marks what a consumer's code can't name. No C# declaration starts with it.
    private const string Hidden = "\0";

    private static string Access(MethodBase? method) =>
        method is null ? Hidden
        : method.IsPublic ? string.Empty
        : (method.IsFamily || method.IsFamilyOrAssembly) && method.DeclaringType is { IsSealed: false } ? Protected
        : Hidden;

    private static bool Visible(FieldInfo field) =>
        field.IsPublic || ((field.IsFamily || field.IsFamilyOrAssembly) && field.DeclaringType is { IsSealed: false });

    private static bool IsInit(MethodInfo setter) =>
        setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit));

    private static string Parameters(MethodBase method, NullabilityInfoContext nullability, bool extension) =>
        string.Join(", ", method.GetParameters().Select((p, i) =>
            $"{(i == 0 && extension ? "this " : string.Empty)}{Name(p.ParameterType, nullability.Create(p))} {p.Name}{Default(p)}"));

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
