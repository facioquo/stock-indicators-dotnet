using System.Collections.Immutable;
using FacioQuo.Stock.Indicators.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace BufferLists;

/// <summary>
/// Pins what the buffer list snapshot generator writes and which lists it refuses, against stand-in
/// library types, so each refusal is a compile error rather than a list that restores wrong numbers.
/// </summary>
[TestClass]
public class ListSnapshotGeneratorTests
{
    // stand-ins for the library types the generator reads
    private const string Library = """
        namespace FacioQuo.Stock.Indicators
        {
            [System.AttributeUsage(System.AttributeTargets.Class)]
            internal sealed class ListSnapshotAttribute : System.Attribute;

            [System.AttributeUsage(System.AttributeTargets.Field)]
            internal sealed class SnapshotWindowAttribute(string capacity) : System.Attribute
            {
                public string Capacity { get; } = capacity;
            }

            public abstract class BufferList<T>
            {
                private protected virtual string? SnapshotIdentity => null;
            }

            public record TestResult(System.DateTime Timestamp, double? Value, int Count, decimal? Price, bool Flag);
        }
        """;

    // preview, for the field keyword
    private static SyntaxTree Parse(string source)
        => CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview));

    private static (ImmutableArray<Diagnostic> Diagnostics, string[] Sources) Run(params string[] lists)
    {
        string[] references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator);

        CSharpCompilation compilation = CSharpCompilation.Create(
            "Probe",
            [Parse(Library), .. lists.Select(Parse)],
            references.Select(static r => MetadataReference.CreateFromFile(r)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new ListSnapshotGenerator()).RunGenerators(compilation);
        GeneratorDriverRunResult run = driver.GetRunResult();

        return (run.Diagnostics, [.. run.GeneratedTrees.Select(static t => t.ToString())]);
    }

    private static string List(string members, string declaration = "public partial class ProbeList : BufferList<TestResult>") => $$"""
        using System.Collections.Generic;

        namespace FacioQuo.Stock.Indicators;

        [ListSnapshot]
        {{declaration}}
        {
            public int LookbackPeriods { get; } = 5;

            private protected override string SnapshotIdentity => "PROBE";

        {{members}}
        }
        """;

    [TestMethod]
    public void SupportedList_WritesEveryFieldThatCanChange()
    {
        (ImmutableArray<Diagnostic> diagnostics, string[] sources) = Run(List("""
                [SnapshotWindow(nameof(LookbackPeriods))]
                private readonly Queue<(double, int)> _window = new();
                private readonly double _k = 2;
                private double _last = double.NaN;
                private bool? _seen;
                private System.DateTime _at;
                public long Total { get; private set; }
            """));

        diagnostics.Should().BeEmpty();
        string source = sources.Should().ContainSingle().Subject;

        // read-only values come from the constructor, so the identity carries them
        source.Should().Contain("SnapshotStateShape => \"LookbackPeriods:int;_k:double|_window:Queue<(double,int)>;_last:double;_seen:bool?;_at:DateTime;Total:long\"");
        source.Should().Contain("SnapshotResultShape => \"TestResult(Timestamp:DateTime,Value:double?,Count:int,Price:decimal?,Flag:bool)\"");
        source.Should().Contain("ReadWindow(reader, this.@LookbackPeriods,");
        source.Should().Contain("((long)count * 37) + (2L * ");
    }

    [TestMethod]
    public void FieldNamedLikeAGeneratedLocal_IsWrittenThroughThis()
    {
        (ImmutableArray<Diagnostic> diagnostics, string[] sources) = Run(List("""
                private double s0;
                private double writer;
            """));

        diagnostics.Should().BeEmpty();
        string source = sources.Should().ContainSingle().Subject;
        source.Should().Contain("writer.Write(this.@writer);");
        source.Should().Contain("this.@s0 = __s0;");
    }

    [TestMethod]
    public void ListsWithOneNameInTwoNamespaces_EachGetCode()
    {
        string other = List(string.Empty).Replace("namespace FacioQuo.Stock.Indicators;", "namespace Other;\nusing FacioQuo.Stock.Indicators;", StringComparison.Ordinal);

        (ImmutableArray<Diagnostic> diagnostics, string[] sources) = Run(List(string.Empty), other);

        diagnostics.Should().BeEmpty();
        sources.Should().HaveCount(2);
    }

    [TestMethod]
    public void NotPartial_IsFQSG001()
        => Ids(List(string.Empty, "public class ProbeList : BufferList<TestResult>")).Should().Equal("FQSG001");

    [TestMethod]
    public void UnsupportedState_IsFQSG002()
    {
        // a list, a read-only struct that holds a reference, and a property with an accessor body
        Ids(List("    private readonly List<double> _values = [];")).Should().Equal("FQSG002");
        Ids(List("    private readonly (Queue<double> Window, int Count) _pair = (new(), 0);")).Should().Equal("FQSG002");
        Ids(List("    public int Seen { get; private set { field = value; } }")).Should().Equal("FQSG002");
    }

    [TestMethod]
    public void PrimaryConstructor_IsFQSG006()
        => Ids(List(string.Empty, "public partial class ProbeList(int start) : BufferList<TestResult>")).Should().Equal("FQSG006");

    [TestMethod]
    public void WindowWithoutCapacity_IsFQSG003()
    {
        Ids(List("    private readonly Queue<double> _window = new();")).Should().Equal("FQSG003");
        Ids(List("""
                [SnapshotWindow("Missing")]
                private readonly Queue<double> _window = new();
            """)).Should().Equal("FQSG003");
    }

    [TestMethod]
    public void ResultMemberOutsideTheConstructor_IsFQSG004()
    {
        string list = List(string.Empty, "public partial class ProbeList : BufferList<ExtraResult>") + """

            public record ExtraResult(System.DateTime Timestamp)
            {
                public double Hidden { get; init; }
            }
            """;

        Ids(list).Should().Equal("FQSG004");

        string withField = List(string.Empty, "public partial class ProbeList : BufferList<FieldResult>") + """

            public record FieldResult(System.DateTime Timestamp)
            {
                public double Hidden;
            }
            """;

        Ids(withField).Should().Equal("FQSG004");
    }

    [TestMethod]
    public void NoIdentity_IsFQSG005()
        => Ids(List(string.Empty).Replace("private protected override string SnapshotIdentity => \"PROBE\";", string.Empty, StringComparison.Ordinal))
            .Should().Equal("FQSG005");

    private static string[] Ids(string list) => [.. Run(list).Diagnostics.Select(static d => d.Id)];
}
