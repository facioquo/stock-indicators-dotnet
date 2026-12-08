using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Utilities;

[TestClass]
public class StringOutFormats : TestBase
{
    private static readonly string NL = Environment.NewLine;

    private static readonly List<Bar> SmallBars = [
        new(new DateTime(2023, 1, 2), 100.5m, 101m, 99.25m, 100.75m, 1500),
        new(new DateTime(2023, 1, 3), 100.75m, 102.125m, 100m, 101.9m, 2000)
    ];

    // Timestamp is declared last to show that it is still written first
    private static readonly List<FormatProbe> Probes = [
        new("plain", 1.5, Match.BullSignal, new DateTime(2024, 1, 2)),
        new("comma, \"quoted\"\nline", double.NaN, Match.None, new DateTime(2024, 1, 3)),
        new(null, double.PositiveInfinity, Match.BearSignal, new DateTime(2024, 1, 4)),
        new("", double.NegativeInfinity, Match.None, new DateTime(2024, 1, 5)),
        new("x", null, Match.None, new DateTime(2024, 1, 6))
    ];

    [TestMethod]
    public void ToStringOut_CsvBars_WritesHeaderAndRows()
    {
        string sut = SmallBars.ToStringOut(OutType.Csv);

        string expected
            = "Timestamp,Open,High,Low,Close,Volume" + NL
            + "2023-01-02T00:00:00,100.5,101,99.25,100.75,1500" + NL
            + "2023-01-03T00:00:00,100.75,102.125,100,101.9,2000" + NL;

        sut.Should().Be(expected);
    }

    [TestMethod]
    public void ToStringOut_JsonBars_WritesCompactArray()
    {
        string sut = SmallBars.ToStringOut(OutType.Json);

        const string expected
            = """[{"Timestamp":"2023-01-02T00:00:00","Open":100.5,"High":101,"Low":99.25,"Close":100.75,"Volume":1500},"""
            + """{"Timestamp":"2023-01-03T00:00:00","Open":100.75,"High":102.125,"Low":100,"Close":101.9,"Volume":2000}]""";

        sut.Should().Be(expected);
    }

    [TestMethod]
    public void ToStringOut_CsvProbes_OrdersEscapesAndBlanksNonFinite()
    {
        string sut = Probes.ToStringOut(OutType.Csv);

        string expected
            = "Timestamp,Label,Score,Signal" + NL
            + "2024-01-02T00:00:00,plain,1.5,BullSignal" + NL
            + "2024-01-03T00:00:00,\"comma, \"\"quoted\"\"\nline\",,None" + NL
            + "2024-01-04T00:00:00,,,BearSignal" + NL
            + "2024-01-05T00:00:00,,,None" + NL
            + "2024-01-06T00:00:00,x,,None" + NL;

        sut.Should().Be(expected);
    }

    [TestMethod]
    public void ToStringOut_JsonProbes_OrdersEscapesAndNullsNonFinite()
    {
        string sut = Probes.ToStringOut(OutType.Json);

        const string expected
            = """[{"Timestamp":"2024-01-02T00:00:00","Label":"plain","Score":1.5,"Signal":100},"""
            + """{"Timestamp":"2024-01-03T00:00:00","Label":"comma, \u0022quoted\u0022\nline","Score":null,"Signal":0},"""
            + """{"Timestamp":"2024-01-04T00:00:00","Label":null,"Score":null,"Signal":-100},"""
            + """{"Timestamp":"2024-01-05T00:00:00","Label":"","Score":null,"Signal":0},"""
            + """{"Timestamp":"2024-01-06T00:00:00","Label":"x","Score":null,"Signal":0}]""";

        sut.Should().Be(expected);
    }

    [TestMethod]
    public void ToStringOut_HiddenAndObsoleteMembers_AreOmitted()
    {
        string csv = Probes.ToStringOut(OutType.Csv);
        string json = Probes.ToStringOut(OutType.Json);

        csv.Should().NotContain(nameof(FormatProbe.Hidden));
        json.Should().NotContain(nameof(FormatProbe.Hidden));
        csv.Should().NotContain("Legacy");
        json.Should().NotContain("Legacy");

        // Bar hides Value and the obsolete Date
        SmallBars.ToStringOut(OutType.Csv).Should().StartWith("Timestamp,Open,High,Low,Close,Volume" + NL);
    }

    [TestMethod]
    public void ToStringOut_AllTypes_FormatsInvariantFullPrecision()
    {
        AllTypes[] source = [new()];

        string csv = source.ToStringOut(OutType.Csv);
        string json = source.ToStringOut(OutType.Json);

        string expectedCsv
            = "Timestamp,DateTimeProperty,DateProperty,DateTimeOffsetProperty,TimeSpanProperty,ByteProperty,ShortProperty,IntProperty,LongProperty,FloatProperty,DoubleProperty,DecimalProperty,CharProperty,BoolProperty,NoXmlProperty,StringProperty" + NL
            + "2023-01-01T14:30:00Z,2023-01-01T09:30:00,2023-01-01,2023-01-01T09:30:00-05:00,01:02:03,255,32767,-2147483648,9223372036854775803,-125.25143,5.251426433759354,7922815.2514264337593543950335,A,True,False,The lazy dog jumped over the sly brown fox." + NL;

        const string expectedJson = """[{"Timestamp":"2023-01-01T14:30:00Z","DateTimeProperty":"2023-01-01T09:30:00","DateProperty":"2023-01-01","DateTimeOffsetProperty":"2023-01-01T09:30:00-05:00","TimeSpanProperty":"01:02:03","ByteProperty":255,"ShortProperty":32767,"IntProperty":-2147483648,"LongProperty":9223372036854775803,"FloatProperty":-125.25143,"DoubleProperty":5.251426433759354,"DecimalProperty":7922815.2514264337593543950335,"CharProperty":"A","BoolProperty":true,"NoXmlProperty":false,"StringProperty":"The lazy dog jumped over the sly brown fox."}]""";

        csv.Should().Be(expectedCsv);
        json.Should().Be(expectedJson);
    }

    [TestMethod]
    public void ToStringOut_OtherCurrentCulture_OutputUnchanged()
    {
        IReadOnlyList<EmaResult> source = Bars.ToEma(20);
        string csv = source.ToStringOut(OutType.Csv);
        string json = source.ToStringOut(OutType.Json);

        CultureInfo original = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            source.ToStringOut(OutType.Csv).Should().Be(csv);
            source.ToStringOut(OutType.Json).Should().Be(json);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [TestMethod]
    public void ToStringOut_EmptySource_WritesHeaderOrEmptyArray()
    {
        FormatProbe[] empty = [];

        empty.ToStringOut(OutType.Csv).Should().Be("Timestamp,Label,Score,Signal" + NL);
        empty.ToStringOut(OutType.Json).Should().Be("[]");
    }

    [TestMethod]
    public void ToStringOut_JsonSingleLevelResults_MatchesGeneratedContext()
    {
        // these declare every member on one type, Timestamp first, with no obsolete members
        IReadOnlyList<EmaResult> ema = Bars.ToEma(20);
        IReadOnlyList<CandleResult> marubozu = Bars.ToMarubozu();

        ema.ToStringOut(OutType.Json).Should().Be(
            JsonSerializer.Serialize(ema, IndicatorJsonContext.Default.IReadOnlyListEmaResult));

        // nested Candle objects and the Match enum included
        marubozu.ToStringOut(OutType.Json).Should().Be(
            JsonSerializer.Serialize(marubozu, IndicatorJsonContext.Default.IReadOnlyListCandleResult));
    }

    [TestMethod]
    public void ToStringOut_ObsoleteResultMember_OmittedUnlikeGeneratedContext()
    {
        IReadOnlyList<UlcerIndexResult> source = Bars.ToUlcerIndex();

        string context = JsonSerializer.Serialize(source, IndicatorJsonContext.Default.IReadOnlyListUlcerIndexResult);

        context.Should().Contain("\"UI\":");
        source.ToStringOut(OutType.Json).Should().NotContain("\"UI\":");
        source.ToStringOut(OutType.Csv).Should().StartWith("Timestamp,UlcerIndex" + NL);
    }

    [TestMethod]
    public void ToStringOut_DerivedResultType_WritesTimestampFirst()
    {
        IReadOnlyList<SmaAnalysisResult> source = Bars.ToSmaAnalysis(10);

        source.ToStringOut(OutType.Csv).Should().StartWith("Timestamp,Mad,Mse,Mape,Sma" + NL);

        using JsonDocument doc = JsonDocument.Parse(source.ToStringOut(OutType.Json));

        doc.RootElement[0].EnumerateObject().Select(static p => p.Name)
            .Should().Equal("Timestamp", "Mad", "Mse", "Mape", "Sma");
    }

    [TestMethod]
    public void ToStringOut_FixedWidthDerivedResultType_KeepsTableColumns()
    {
        // the table keeps its reflection order: derived members before inherited ones
        IReadOnlyList<SmaAnalysisResult> source = Bars.ToSmaAnalysis(10);

        string table = source.ToStringOut(OutType.FixedWidth);
        string[] header = table.Split(NL)[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);

        header.Should().Equal("i", "Mad", "Mse", "Mape", "Timestamp", "Sma");
        table.Should().Be(source.ToStringOut());
    }

    [TestMethod]
    public void ToStringOut_JsonResults_RoundTrips()
    {
        IReadOnlyList<MacdResult> expected = Bars.ToMacd();

        IReadOnlyList<MacdResult> actual = JsonSerializer.Deserialize(
            expected.ToStringOut(OutType.Json), IndicatorJsonContext.Default.IReadOnlyListMacdResult);

        actual.Should().Equal(expected);
    }

    [TestMethod]
    public void ToStringOut_CsvResults_RoundTripsValues()
    {
        IReadOnlyList<EmaResult> expected = Bars.ToEma(20);

        string[] lines = expected.ToStringOut(OutType.Csv).Split(NL);

        lines[0].Should().Be("Timestamp,Ema");
        lines.Should().HaveCount(expected.Count + 2); // header + rows + trailing newline
        lines[^1].Should().BeEmpty();

        for (int i = 0; i < expected.Count; i++)
        {
            string[] fields = lines[i + 1].Split(',');

            DateTime.Parse(fields[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
                .Should().Be(expected[i].Timestamp);

            double? ema = fields[1].Length == 0 ? null : double.Parse(fields[1], CultureInfo.InvariantCulture);
            ema.Should().Be(expected[i].Ema);
        }
    }

    [TestMethod]
    public void ToStringOut_TimestampNotPublicOnType_ReadThroughISeries()
    {
        ExplicitProbe[] explicitSource = [new(2.5)];
        IReadOnlyList<IBar> interfaceSource = SmallBars;

        explicitSource.ToStringOut(OutType.Csv).Should().Be(
            "Timestamp,Price" + NL + "2024-01-02T00:00:00,2.5" + NL);
        explicitSource.ToStringOut(OutType.Json).Should().Be(
            """[{"Timestamp":"2024-01-02T00:00:00","Price":2.5}]""");

        interfaceSource.ToStringOut(OutType.Csv).Should().Be(SmallBars.ToStringOut(OutType.Csv));
        interfaceSource.ToStringOut(OutType.Json).Should().Be(SmallBars.ToStringOut(OutType.Json));
    }

    [TestMethod]
    public void ToStringOut_IndexerMember_IsSkipped()
    {
        IndexerProbe[] source = [new()];

        source.ToStringOut(OutType.Csv).Should().Be(
            "Timestamp,Price" + NL + "2024-01-02T00:00:00,1" + NL);
        source.ToStringOut(OutType.Json).Should().Be(
            """[{"Timestamp":"2024-01-02T00:00:00","Price":1}]""");
    }

    [TestMethod]
    public void ToStringOut_UnsupportedMemberType_ThrowsNotSupportedException()
    {
        UnsupportedProbe[] source = [new()];

        FluentActions.Invoking(() => source.ToStringOut(OutType.Csv))
            .Should().ThrowExactly<NotSupportedException>()
            .WithMessage("*'Values'*");

        FluentActions.Invoking(() => source.ToStringOut(OutType.Json))
            .Should().ThrowExactly<NotSupportedException>()
            .WithMessage("*'Values'*");
    }

    [TestMethod]
    public void ToStringOut_OtherFormattableMember_WritesInvariantText()
    {
        GuidProbe[] source = [new()];

        source.ToStringOut(OutType.Csv).Should().Be(
            "Timestamp,Id" + NL + "2024-01-02T00:00:00,00000000-0000-0000-0000-000000000001" + NL);
        source.ToStringOut(OutType.Json).Should().Be(
            """[{"Timestamp":"2024-01-02T00:00:00","Id":"00000000-0000-0000-0000-000000000001"}]""");
    }

    [TestMethod]
    public void ToStringOut_TimeOnlyMember_KeepsSecondsAndFraction()
    {
        TimeProbe[] source = [new(new TimeOnly(9, 30, 15, 250)), new(new TimeOnly(9, 30))];

        source.ToStringOut(OutType.Csv).Should().Be(
            "Timestamp,At" + NL
            + "2024-01-02T00:00:00,09:30:15.2500000" + NL
            + "2024-01-02T00:00:00,09:30:00" + NL);

        source.ToStringOut(OutType.Json).Should().Be(
            """[{"Timestamp":"2024-01-02T00:00:00","At":"09:30:15.2500000"},{"Timestamp":"2024-01-02T00:00:00","At":"09:30:00"}]""");
    }

    [TestMethod]
    public void ToStringOut_WideAndHalfNumbers_WritesJsonNumbers()
    {
        NumberProbe[] source = [new((Half)1.5f), new(Half.NaN)];

        const string big = "170141183460469231731687303715884105727";
        const string unsigned = "340282366920938463463374607431768211455";

        source.ToStringOut(OutType.Csv).Should().Be(
            "Timestamp,Big,Unsigned,Small" + NL
            + $"2024-01-02T00:00:00,{big},{unsigned},1.5" + NL
            + $"2024-01-02T00:00:00,{big},{unsigned}," + NL);

        source.ToStringOut(OutType.Json).Should().Be(
            $$"""[{"Timestamp":"2024-01-02T00:00:00","Big":{{big}},"Unsigned":{{unsigned}},"Small":1.5},"""
            + $$"""{"Timestamp":"2024-01-02T00:00:00","Big":{{big}},"Unsigned":{{unsigned}},"Small":null}]""");
    }

    [TestMethod]
    public void ToStringOut_CsvEdgeValues_QuotesOnlyWhenNeeded()
    {
        DateTime local = new(2024, 1, 2, 9, 30, 0, 125, DateTimeKind.Local);
        DateTime unspecified = new(2024, 1, 2, 9, 30, 0, 125);
        string localText = "2024-01-02T09:30:00.125" + local.ToString("zzz", CultureInfo.InvariantCulture);

        EdgeProbe[] source = [
            new("carriage\rreturn", local),
            new("  padded  ", unspecified)
        ];

        source.ToStringOut(OutType.Csv).Should().Be(
            "Timestamp,Label,When" + NL
            + "2024-01-02T00:00:00,\"carriage\rreturn\"," + localText + NL
            + "2024-01-02T00:00:00,  padded  ,2024-01-02T09:30:00.125" + NL);

        source.ToStringOut(OutType.Json).Should().Be(
            "[{\"Timestamp\":\"2024-01-02T00:00:00\",\"Label\":\"carriage\\rreturn\",\"When\":\"" + localText + "\"},"
            + "{\"Timestamp\":\"2024-01-02T00:00:00\",\"Label\":\"  padded  \",\"When\":\"2024-01-02T09:30:00.125\"}]");
    }

    [TestMethod]
    public void ToStringOut_CsvNestedMember_WritesQuotedJsonText()
    {
        CandleResult result = Bars.ToMarubozu().First(static r => r.Match != Match.None);

        string candle = JsonSerializer.Serialize(result.Candle, IndicatorJsonContext.Default.CandleProperties);
        string price = result.Price.Value.ToString(CultureInfo.InvariantCulture);
        string timestamp = result.Timestamp.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);

        CandleResult[] source = [result];

        source.ToStringOut(OutType.Csv).Should().Be(
            "Timestamp,Price,Match,Candle" + NL
            + $"{timestamp},{price},{result.Match},\"{candle.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" + NL);
    }

    [TestMethod]
    public void ToStringOut_UndefinedOutType_ThrowsArgumentOutOfRangeException()
        => FluentActions
            .Invoking(static () => Bars.ToStringOut((OutType)9))
            .Should().ThrowExactly<ArgumentOutOfRangeException>()
            .WithParameterName("outType");

    [TestMethod]
    public void ToStringOut_NullSource_ThrowsArgumentNullException()
        => FluentActions
            .Invoking(static () => ((IEnumerable<FormatProbe>)null).ToStringOut(OutType.Csv))
            .Should().ThrowExactly<ArgumentNullException>();

    private sealed class ExplicitProbe(double price) : ISeries
    {
        DateTime ISeries.Timestamp => new(2024, 1, 2);

        public double Price { get; } = price;
    }

    private sealed class IndexerProbe : ISeries
    {
        public DateTime Timestamp { get; } = new(2024, 1, 2);

        public int Price { get; } = 1;

        public int this[int index] => index + Price;
    }

    private sealed class UnsupportedProbe : ISeries
    {
        public DateTime Timestamp { get; } = new(2024, 1, 2);

        public List<int> Values { get; } = [1, 2];
    }

    private sealed class GuidProbe : ISeries
    {
        public DateTime Timestamp { get; } = new(2024, 1, 2);

        public Guid Id { get; } = new("00000000-0000-0000-0000-000000000001");
    }

    private sealed class TimeProbe(TimeOnly at) : ISeries
    {
        public DateTime Timestamp { get; } = new(2024, 1, 2);

        public TimeOnly At { get; } = at;
    }

    private sealed class NumberProbe(Half small) : ISeries
    {
        public DateTime Timestamp { get; } = new(2024, 1, 2);

        public Int128 Big { get; } = Int128.MaxValue;

        public UInt128 Unsigned { get; } = UInt128.MaxValue;

        public Half Small { get; } = small;
    }

    private sealed record EdgeProbe(string Label, DateTime When) : ISeries
    {
        public DateTime Timestamp { get; } = new(2024, 1, 2);
    }

    private sealed record FormatProbe(
        string Label,
        double? Score,
        Match Signal,
        DateTime Timestamp) : ISeries
    {
        [JsonIgnore]
        public double Hidden => Score ?? 0;

        [Obsolete("Test member.")]
        public double Legacy => Score ?? 0;
    }
}
