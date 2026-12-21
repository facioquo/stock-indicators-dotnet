using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FacioQuo.Stock.Indicators.Generators;

/// <summary>
/// Writes the snapshot code of each buffer list marked <c>[ListSnapshot]</c>: its state from every
/// field that can change after construction, and its results by column.
/// </summary>
/// <remarks>
/// Nothing is written by hand, so a field added to a list is saved without anyone remembering to.
/// A field or result member of a type the generator cannot write is a compile error.
/// </remarks>
[Generator(LanguageNames.CSharp)]
public sealed class ListSnapshotGenerator : IIncrementalGenerator
{
    private const string MarkerName = "FacioQuo.Stock.Indicators.ListSnapshotAttribute";
    private const string WindowName = "FacioQuo.Stock.Indicators.SnapshotWindowAttribute";
    private const string IndicatorsNamespace = "FacioQuo.Stock.Indicators";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<ListModel> lists = context.SyntaxProvider.ForAttributeWithMetadataName(
            MarkerName,
            static (node, _) => node is ClassDeclarationSyntax,
            static (ctx, _) => Build((INamedTypeSymbol)ctx.TargetSymbol));

        context.RegisterSourceOutput(lists, static (spc, model) => {
            foreach (Diagnostic diagnostic in model.Diagnostics)
            {
                spc.ReportDiagnostic(diagnostic);
            }

            if (model.Source is not null)
            {
                spc.AddSource(model.HintName, model.Source);
            }
        });
    }

    private static ListModel Build(INamedTypeSymbol list)
    {
        List<Diagnostic> diagnostics = [];
        Location location = list.Locations.FirstOrDefault() ?? Location.None;
        string hintName = $"{list.ToDisplayString().Replace('.', '_')}.Snapshot.g.cs";

        if (list.ContainingType is not null
            || list.IsGenericType
            || list.DeclaringSyntaxReferences.Any(static r => r.GetSyntax() is ClassDeclarationSyntax c
                && !c.Modifiers.Any(static m => m.ValueText == "partial"))
            || list.BaseType is not { } baseType
            || !IsType(baseType, IndicatorsNamespace, "BufferList`1"))
        {
            diagnostics.Add(Diagnostic.Create(Diagnostics.NotAPartialList, location, list.Name));
            return new ListModel(hintName, null, diagnostics);
        }

        // a primary constructor parameter is captured state that is not a member, so nothing could save it
        if (list.DeclaringSyntaxReferences.Any(static r => r.GetSyntax() is ClassDeclarationSyntax { ParameterList: not null }))
        {
            diagnostics.Add(Diagnostic.Create(Diagnostics.PrimaryConstructor, location, list.Name));
        }

        if (!list.GetMembers("SnapshotIdentity").OfType<IPropertySymbol>().Any(static p => p.IsOverride))
        {
            diagnostics.Add(Diagnostic.Create(Diagnostics.NoIdentity, location, list.Name));
        }

        (List<StateMember> config, List<StateMember> state) = ReadMembers(list, diagnostics);
        ResultModel? result = ReadResult((INamedTypeSymbol)baseType.TypeArguments[0], location, diagnostics);

        return diagnostics.Count > 0 || result is null
            ? new ListModel(hintName, null, diagnostics)
            : new ListModel(hintName, Emitter.Emit(list, config, state, result), diagnostics);
    }

    // every instance field, including the compiler's backing fields, in declaration order: a read-only value
    // is configuration, which a restore compares; everything else is state, which a restore replaces
    private static (List<StateMember> Config, List<StateMember> State) ReadMembers(INamedTypeSymbol list, List<Diagnostic> diagnostics)
    {
        List<StateMember> config = [];
        List<StateMember> state = [];

        IEnumerable<(IFieldSymbol Field, ISymbol Owner)> fields = list.GetMembers()
            .OfType<IFieldSymbol>()
            .Where(static f => !f.IsStatic && !f.IsConst)
            .Select(static f => (Field: f, Owner: f.AssociatedSymbol ?? f))
            .OrderBy(static m => m.Owner.Locations.FirstOrDefault()?.SourceTree?.FilePath ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(static m => m.Owner.Locations.FirstOrDefault()?.SourceSpan.Start ?? 0);

        foreach ((IFieldSymbol field, ISymbol owner) in fields)
        {
            Location location = owner.Locations.FirstOrDefault() ?? Location.None;
            ITypeSymbol type = field.Type;

            // a property whose accessors use the field keyword or another body is not a plain value
            if (owner is IPropertySymbol property && !IsAutoProperty(property))
            {
                diagnostics.Add(Diagnostic.Create(
                    Diagnostics.UnsupportedState, location, owner.Name, list.Name, "a property with an accessor body"));
                continue;
            }

            if (field.IsReadOnly && type.IsValueType)
            {
                if (Kinds.Scalar(type) is { } value)
                {
                    config.Add(StateMember.ForScalar(owner.Name, value));
                }
                else
                {
                    diagnostics.Add(Diagnostic.Create(
                        Diagnostics.UnsupportedState, location, owner.Name, list.Name, $"of type '{type.ToDisplayString()}'"));
                }

                continue;
            }

            if (!field.IsReadOnly && Kinds.Scalar(type) is { } scalar)
            {
                state.Add(StateMember.ForScalar(owner.Name, scalar));
                continue;
            }

            if (Kinds.Window(type) is { } elements)
            {
                if (WindowCapacity(owner, list) is { } capacity)
                {
                    state.Add(StateMember.ForWindow(owner.Name, elements, capacity));
                }
                else
                {
                    diagnostics.Add(Diagnostic.Create(Diagnostics.WindowWithoutCapacity, location, owner.Name, list.Name));
                }

                continue;
            }

            diagnostics.Add(Diagnostic.Create(
                Diagnostics.UnsupportedState, location, owner.Name, list.Name, $"of type '{type.ToDisplayString()}'"));
        }

        return (config, state);
    }

    private static string? WindowCapacity(ISymbol member, INamedTypeSymbol list)
    {
        AttributeData? window = member.GetAttributes()
            .FirstOrDefault(static a => a.AttributeClass?.ToDisplayString() == WindowName);

        if (window is null
            || window.ConstructorArguments.Length != 1
            || window.ConstructorArguments[0].Value is not string capacity)
        {
            return null;
        }

        // the capacity is an int member of the list, read when the window is restored
        bool isInt = list.GetMembers(capacity).Any(static m => m switch {
            IPropertySymbol p => !p.IsStatic && p.Type.SpecialType == SpecialType.System_Int32,
            IFieldSymbol f => !f.IsStatic && f.Type.SpecialType == SpecialType.System_Int32,
            _ => false
        });

        return isInt ? capacity : null;
    }

    private static bool IsAutoProperty(IPropertySymbol property)
        => !property.IsIndexer
        && property.DeclaringSyntaxReferences.Any(static r => r.GetSyntax() is PropertyDeclarationSyntax {
            ExpressionBody: null,
            AccessorList: { } accessors
        } && accessors.Accessors.All(static a => a.Body is null && a.ExpressionBody is null));

    /// <summary>
    /// Gets whether a type is the named generic type, by namespace and metadata name.
    /// </summary>
    /// <param name="type">Type to check.</param>
    /// <param name="ns">Containing namespace.</param>
    /// <param name="metadataName">Metadata name, such as <c>Queue`1</c>.</param>
    /// <returns><c>true</c> when it is.</returns>
    internal static bool IsType(INamedTypeSymbol type, string ns, string metadataName)
        => type.OriginalDefinition.MetadataName == metadataName
        && type.OriginalDefinition.ContainingNamespace.ToDisplayString() == ns;

    // the result type's constructor that takes every member it sets, so each result is rebuilt whole
    private static ResultModel? ReadResult(INamedTypeSymbol result, Location location, List<Diagnostic> diagnostics)
    {
        List<IPropertySymbol> settable = [.. AllProperties(result)
            .Where(static p => !p.IsStatic && p.SetMethod is not null)];

        IMethodSymbol? constructor = result.InstanceConstructors
            .Where(c => c.DeclaredAccessibility == Accessibility.Public
                && c.Parameters.Length > 0
                && !(c.Parameters.Length == 1 && SymbolEqualityComparer.Default.Equals(c.Parameters[0].Type, result)))
            .OrderByDescending(static c => c.Parameters.Length)
            .FirstOrDefault();

        if (constructor is null)
        {
            diagnostics.Add(Diagnostic.Create(Diagnostics.UnsupportedResult, location, result.Name, "it has no public constructor"));
            return null;
        }

        List<ResultColumn> columns = [];

        foreach (IParameterSymbol parameter in constructor.Parameters)
        {
            IPropertySymbol? property = settable.FirstOrDefault(p => p.Name == parameter.Name
                && SymbolEqualityComparer.Default.Equals(p.Type, parameter.Type));

            if (property is null || Kinds.Scalar(parameter.Type) is not { } scalar)
            {
                diagnostics.Add(Diagnostic.Create(
                    Diagnostics.UnsupportedResult, location, result.Name,
                    $"constructor parameter {parameter.Name} is not a member of a type it can write"));
                return null;
            }

            columns.Add(new ResultColumn(parameter.Name, scalar));
        }

        // a field, or a member the constructor does not take, would come back as its default
        if (AllFields(result).FirstOrDefault() is { } resultField)
        {
            diagnostics.Add(Diagnostic.Create(
                Diagnostics.UnsupportedResult, location, result.Name, $"field {resultField.Name} is not a constructor parameter"));
            return null;
        }

        foreach (IPropertySymbol property in settable)
        {
            if (!columns.Any(c => c.Name == property.Name))
            {
                diagnostics.Add(Diagnostic.Create(
                    Diagnostics.UnsupportedResult, location, result.Name,
                    $"member {property.Name} is not a constructor parameter"));
                return null;
            }
        }

        return new ResultModel(result.ToDisplayString(FullyQualified), result.Name, columns);
    }

    private static IEnumerable<IFieldSymbol> AllFields(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? t = type; t is not null && t.SpecialType != SpecialType.System_Object; t = t.BaseType)
        {
            foreach (IFieldSymbol field in t.GetMembers().OfType<IFieldSymbol>())
            {
                if (!field.IsStatic && !field.IsConst && !field.IsImplicitlyDeclared)
                {
                    yield return field;
                }
            }
        }
    }

    private static IEnumerable<IPropertySymbol> AllProperties(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? t = type; t is not null && t.SpecialType != SpecialType.System_Object; t = t.BaseType)
        {
            foreach (IPropertySymbol property in t.GetMembers().OfType<IPropertySymbol>())
            {
                yield return property;
            }
        }
    }

    internal static readonly SymbolDisplayFormat FullyQualified = SymbolDisplayFormat.FullyQualifiedFormat;

    private sealed class ListModel(string hintName, string? source, List<Diagnostic> diagnostics)
    {
        internal string HintName { get; } = hintName;

        internal string? Source { get; } = source;

        internal ImmutableArray<Diagnostic> Diagnostics { get; } = [.. diagnostics];
    }
}

/// <summary>
/// A type the generator can write: its shape name, its column width, and how to write and read it.
/// </summary>
/// <param name="name">The type as the shape string names it.</param>
/// <param name="width">Bytes one value takes in a result column.</param>
/// <param name="isNullable">Whether the type is nullable.</param>
/// <param name="column">Suffix of the <c>SnapshotColumns</c> methods for the underlying type.</param>
/// <param name="state">The underlying C# type.</param>
internal sealed class ScalarKind(string name, int width, bool isNullable, string column, string state)
{
    /// <summary>
    /// Gets the type as the shape string names it, such as <c>double?</c>.
    /// </summary>
    internal string Name { get; } = name;

    /// <summary>
    /// Gets the bytes one value takes in a result column.
    /// </summary>
    internal int Width { get; } = width;

    /// <summary>
    /// Gets whether the type is nullable, which adds a bitmap to a result column and a flag to state.
    /// </summary>
    internal bool IsNullable { get; } = isNullable;

    /// <summary>
    /// Gets the suffix of the <c>SnapshotColumns</c> methods for the underlying type, such as <c>Double</c>.
    /// </summary>
    internal string Column { get; } = column;

    /// <summary>
    /// Gets the underlying C# type, such as <c>double</c>.
    /// </summary>
    internal string State { get; } = state;
}

internal static class Kinds
{
    internal static ScalarKind? Scalar(ITypeSymbol type)
    {
        bool nullable = false;

        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } wrapper)
        {
            nullable = true;
            type = wrapper.TypeArguments[0];
        }

        (string Name, int Width, string Column)? kind = KindOf(type.SpecialType);

        if (kind is not { } k)
        {
            return null;
        }

        string state = k.Name == "DateTime" ? "global::System.DateTime" : k.Name;
        return new ScalarKind(nullable ? k.Name + "?" : k.Name, k.Width, nullable, k.Column, state);
    }

    // the types a snapshot can write; every other type is a compile error at the list
    private static (string Name, int Width, string Column)? KindOf(SpecialType type)
    {
        if (type == SpecialType.System_Double)
        {
            return ("double", 8, "Double");
        }

        if (type == SpecialType.System_Int32)
        {
            return ("int", 4, "Int32");
        }

        if (type == SpecialType.System_Int64)
        {
            return ("long", 8, "Int64");
        }

        if (type == SpecialType.System_Decimal)
        {
            return ("decimal", 16, "Decimal");
        }

        if (type == SpecialType.System_Boolean)
        {
            return ("bool", 1, "Boolean");
        }

        return type == SpecialType.System_DateTime ? ("DateTime", 8, "Timestamp") : null;
    }

    // a Queue of a non-nullable scalar, or of a tuple of them
    internal static ImmutableArray<ScalarKind>? Window(ITypeSymbol type)
    {
        if (type is not INamedTypeSymbol { IsGenericType: true } named
            || !ListSnapshotGenerator.IsType(named, "System.Collections.Generic", "Queue`1"))
        {
            return null;
        }

        ITypeSymbol element = named.TypeArguments[0];

        ImmutableArray<ITypeSymbol> parts = element is INamedTypeSymbol { IsTupleType: true } tuple
            ? [.. tuple.TupleElements.Select(static e => e.Type)]
            : [element];

        List<ScalarKind> kinds = [];

        foreach (ITypeSymbol part in parts)
        {
            if (Scalar(part) is not { IsNullable: false } kind)
            {
                return null;
            }

            kinds.Add(kind);
        }

        return [.. kinds];
    }
}

internal sealed class StateMember
{
    private StateMember(string name, ScalarKind? scalar, ImmutableArray<ScalarKind> elements, string? capacity)
    {
        Name = name;
        Scalar = scalar;
        Elements = elements;
        Capacity = capacity;
    }

    internal string Name { get; }

    internal ScalarKind? Scalar { get; }

    internal ImmutableArray<ScalarKind> Elements { get; }

    internal string? Capacity { get; }

    internal string Shape => Scalar is { } scalar
        ? $"{Name}:{scalar.Name}"
        : Elements.Length == 1
            ? $"{Name}:Queue<{Elements[0].Name}>"
            : $"{Name}:Queue<({string.Join(",", Elements.Select(static e => e.Name))})>";

    internal static StateMember ForScalar(string name, ScalarKind scalar) => new(name, scalar, [], null);

    internal static StateMember ForWindow(string name, ImmutableArray<ScalarKind> elements, string capacity)
        => new(name, null, elements, capacity);
}

internal sealed class ResultColumn(string name, ScalarKind kind)
{
    internal string Name { get; } = name;

    internal ScalarKind Kind { get; } = kind;
}

internal sealed class ResultModel(string fullName, string name, List<ResultColumn> columns)
{
    internal string FullName { get; } = fullName;

    internal string Name { get; } = name;

    internal List<ResultColumn> Columns { get; } = columns;

    internal string Shape => $"{Name}({string.Join(",", Columns.Select(static c => $"{c.Name}:{c.Kind.Name}"))})";
}

internal sealed class Emitter
{
    private const string Codec = "global::FacioQuo.Stock.Indicators.SnapshotCodec";
    private const string Columns = "global::FacioQuo.Stock.Indicators.SnapshotColumns";

    private readonly StringBuilder _source = new();

    internal static string Emit(INamedTypeSymbol list, List<StateMember> config, List<StateMember> state, ResultModel result)
    {
        Emitter e = new();
        string ns = list.ContainingNamespace.IsGlobalNamespace ? string.Empty : list.ContainingNamespace.ToDisplayString();

        e.Line("// <auto-generated/>");
        e.Line("#nullable enable");
        e.Line();

        if (ns.Length > 0)
        {
            e.Line($"namespace {ns};");
            e.Line();
        }

        e.Line($"partial class {list.Name}");
        e.Line("{");
        e.Line($"    private protected override global::System.Type SnapshotType => typeof({list.Name});");
        e.Line();
        e.Line($"    private protected override string SnapshotStateShape => \"{string.Join(";", config.Select(static m => m.Shape))}|{string.Join(";", state.Select(static m => m.Shape))}\";");
        e.Line();
        e.Line($"    private protected override string SnapshotResultShape => \"{result.Shape}\";");
        e.Line();
        e.EmitConfig(config);
        e.EmitState(state);
        e.EmitResults(result);
        e.Line("}");

        return e._source.ToString();
    }

    private void Line(string text = "") => _source.Append(text).Append('\n');

    // read-only values, compared on restore so a snapshot never resumes a list configured differently
    private void EmitConfig(List<StateMember> config)
    {
        Line("    private protected override void WriteSnapshotConfig(global::System.IO.BinaryWriter writer)");
        Line("    {");

        foreach (StateMember m in config)
        {
            Line(m.Scalar!.IsNullable
                ? $"        writer.Write(this.@{m.Name}.HasValue); {WriteValue("writer", $"this.@{m.Name}.GetValueOrDefault()", m.Scalar)};"
                : $"        {WriteValue("writer", $"this.@{m.Name}", m.Scalar)};");
        }

        Line("    }");
        Line();
    }

    private void EmitState(List<StateMember> state)
    {
        Line("    private protected override void WriteSnapshotState(global::System.IO.BinaryWriter writer)");
        Line("    {");

        foreach (StateMember m in state)
        {
            if (m.Scalar is { IsNullable: true } nullable)
            {
                Line($"        writer.Write(this.@{m.Name}.HasValue);");
                Line($"        {WriteValue("writer", $"this.@{m.Name}.GetValueOrDefault()", nullable)};");
            }
            else if (m.Scalar is { } scalar)
            {
                Line($"        {WriteValue("writer", $"this.@{m.Name}", scalar)};");
            }
            else
            {
                string write = m.Elements.Length == 1
                    ? $"{WriteValue("w", "e", m.Elements[0])}; "
                    : string.Concat(m.Elements.Select(static (k, i) => $"{WriteValue("w", $"e.Item{i + 1}", k)}; "));

                Line($"        {Codec}.WriteWindow(writer, this.@{m.Name}, static (w, e) => {{ {write}}});");
            }
        }

        Line("    }");
        Line();
        Line("    private protected override global::System.Action ReadSnapshotState(global::System.IO.BinaryReader reader)");
        Line("    {");

        for (int i = 0; i < state.Count; i++)
        {
            StateMember m = state[i];

            if (m.Scalar is { IsNullable: true } nullable)
            {
                Line($"        bool __h{i} = {Codec}.ReadFlag(reader);");
                Line($"        {nullable.State} __v{i} = {ReadValue("reader", nullable)};");
                Line($"        {nullable.State}? __s{i} = __h{i} ? __v{i} : null;");
            }
            else if (m.Scalar is { } scalar)
            {
                Line($"        {scalar.State} __s{i} = {ReadValue("reader", scalar)};");
            }
            else
            {
                string element = m.Elements.Length == 1
                    ? ReadValue("r", m.Elements[0])
                    : $"({string.Join(", ", m.Elements.Select(static k => ReadValue("r", k)))})";

                Line($"        var __s{i} = {Codec}.ReadWindow(reader, this.@{m.Capacity}, static r => {element});");
            }
        }

        Line();
        Line("        return () => {");

        for (int i = 0; i < state.Count; i++)
        {
            StateMember m = state[i];
            Line(m.Scalar is null
                ? $"            {Codec}.LoadWindow(this.@{m.Name}, __s{i});"
                : $"            this.@{m.Name} = __s{i};");
        }

        Line("        };");
        Line("    }");
        Line();
    }

    private void EmitResults(ResultModel result)
    {
        int width = result.Columns.Sum(static c => c.Kind.Width);
        int bitmaps = result.Columns.Count(static c => c.Kind.IsNullable);

        Line("    private protected override long SnapshotResultsLength(int count)");
        Line($"        => ((long)count * {width}) + ({bitmaps}L * {Columns}.BitmapLength(count));");
        Line();
        Line($"    private protected override void WriteSnapshotResults(global::System.Span<byte> output, global::System.ReadOnlySpan<{result.FullName}> results)");
        Line("    {");
        Line("        int n = results.Length;");
        Line("        int o = 0;");

        for (int c = 0; c < result.Columns.Count; c++)
        {
            ResultColumn column = result.Columns[c];
            ScalarKind kind = column.Kind;

            Line();
            Line($"        // {column.Name}: {kind.Name}");

            if (kind.IsNullable)
            {
                Line($"        global::System.Span<byte> b{c} = output.Slice(o, {Columns}.BitmapLength(n));");
                Line($"        o += b{c}.Length;");
            }

            Line($"        global::System.Span<byte> c{c} = output.Slice(o, n * {kind.Width});");
            Line($"        o += c{c}.Length;");
            Line("        for (int i = 0; i < n; i++)");
            Line("        {");

            if (kind.IsNullable)
            {
                Line($"            if (results[i].{column.Name} is {{ }} v)");
                Line("            {");
                Line($"                {Columns}.SetHasValue(b{c}, i);");
                Line($"                {Columns}.Write{kind.Column}(c{c}, i, v);");
                Line("            }");
            }
            else
            {
                Line($"            {Columns}.Write{kind.Column}(c{c}, i, results[i].{column.Name});");
            }

            Line("        }");
        }

        Line("    }");
        Line();
        Line($"    private protected override {result.FullName}[] ReadSnapshotResults(global::System.ReadOnlySpan<byte> input, int count)");
        Line("    {");
        Line("        int o = 0;");

        for (int c = 0; c < result.Columns.Count; c++)
        {
            ScalarKind kind = result.Columns[c].Kind;

            if (kind.IsNullable)
            {
                Line($"        global::System.ReadOnlySpan<byte> b{c} = input.Slice(o, {Columns}.BitmapLength(count));");
                Line($"        o += b{c}.Length;");
                Line($"        {Columns}.ThrowIfPaddingSet(b{c}, count);");
            }

            Line($"        global::System.ReadOnlySpan<byte> c{c} = input.Slice(o, count * {kind.Width});");
            Line($"        o += c{c}.Length;");
        }

        Line();
        Line($"        var results = new {result.FullName}[count];");
        Line("        for (int i = 0; i < count; i++)");
        Line("        {");
        Line($"            results[i] = new {result.FullName}(");

        for (int c = 0; c < result.Columns.Count; c++)
        {
            ScalarKind kind = result.Columns[c].Kind;
            string read = $"{Columns}.Read{kind.Column}(c{c}, i)";
            string value = kind.IsNullable ? $"{Columns}.HasValue(b{c}, i) ? ({kind.State}?){read} : null" : read;

            Line($"                {value}{(c < result.Columns.Count - 1 ? "," : ");")}");
        }

        Line("        }");
        Line();
        Line("        return results;");
        Line("    }");
    }

    private static string WriteValue(string writer, string value, ScalarKind kind)
        => kind.Column == "Timestamp" ? $"{writer}.Write({Codec}.ToStored({value}))" : $"{writer}.Write({value})";

    private static string ReadValue(string reader, ScalarKind kind) => kind.Column switch {
        "Double" => $"{reader}.ReadDouble()",
        "Int32" => $"{reader}.ReadInt32()",
        "Int64" => $"{reader}.ReadInt64()",
        "Decimal" => $"{Columns}.ReadDecimal({reader})",
        "Boolean" => $"{Codec}.ReadFlag({reader})",
        "Timestamp" => $"{Codec}.FromStored({reader}.ReadInt64())",
        _ => throw new InvalidOperationException(kind.Column)
    };
}

internal static class Diagnostics
{
    private const string Category = "Snapshot";

    internal static readonly DiagnosticDescriptor NotAPartialList = new(
        "FQSG001",
        "Snapshot list must be a partial top-level buffer list",
        "'{0}' is marked [ListSnapshot] but is not a partial, non-generic, top-level class deriving directly from BufferList<TResult>",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor UnsupportedState = new(
        "FQSG002",
        "Snapshot list state member has an unsupported type",
        "'{0}' in '{1}' is {2}, which a list snapshot cannot write",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor WindowWithoutCapacity = new(
        "FQSG003",
        "Snapshot list window needs a capacity",
        "Window '{0}' in '{1}' needs [SnapshotWindow(nameof(...))] naming an int member that bounds it",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor UnsupportedResult = new(
        "FQSG004",
        "Snapshot list result type is not supported",
        "Result type '{0}' cannot be written to a list snapshot: {1}",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor PrimaryConstructor = new(
        "FQSG006",
        "Snapshot list cannot have a primary constructor",
        "'{0}' is marked [ListSnapshot] but has a primary constructor, whose captured parameters a snapshot cannot save; use a regular constructor and fields",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);

    internal static readonly DiagnosticDescriptor NoIdentity = new(
        "FQSG005",
        "Snapshot list has no identity",
        "'{0}' is marked [ListSnapshot] but does not override SnapshotIdentity",
        Category, DiagnosticSeverity.Error, isEnabledByDefault: true);
}
