using System.Diagnostics.CodeAnalysis;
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

    private static readonly List<FormatProbe> Probes = [
        new(new DateTime(2024, 1, 2), "plain", 1.5, Match.BullSignal),
        new(new DateTime(2024, 1, 3), "comma, \"quoted\"\nline", double.NaN, Match.None),
        new(new DateTime(2024, 1, 4), null, null, Match.BearSignal),
        new(new DateTime(2024, 1, 5, 9, 30, 15, 250), "carriage\rreturn", 0.1 + 0.2, Match.None)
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
    public void ToStringOut_JsonBars_WritesLiteralJson()
    {
        string sut = SmallBars.ToStringOut(OutType.Json);

        const string expected
            = """[{"Timestamp":"2023-01-02T00:00:00","Open":100.5,"High":101,"Low":99.25,"Close":100.75,"Volume":1500},"""
            + """{"Timestamp":"2023-01-03T00:00:00","Open":100.75,"High":102.125,"Low":100,"Close":101.9,"Volume":2000}]""";

        sut.Should().Be(expected);
    }

    [TestMethod]
    public void ToStringOut_CsvDatesAndNonFinite_WritesLiteralValues()
    {
        ValueProbe[] source = [
            new(
                new DateTime(2024, 1, 2, 9, 30, 0, DateTimeKind.Utc),
                new DateOnly(2024, 1, 2),
                new DateTimeOffset(2024, 1, 2, 9, 30, 15, TimeSpan.FromHours(-5)),
                float.NaN,
                double.PositiveInfinity),
            new(
                new DateTime(2024, 1, 3),
                new DateOnly(2024, 1, 3),
                new DateTimeOffset(2024, 1, 3, 0, 0, 0, TimeSpan.Zero),
                1.25f,
                double.NegativeInfinity)
        ];

        source.ToStringOut(OutType.Csv).Should().Be(
            "Timestamp,Day,At,Ratio,Score" + NL
            + "2024-01-02T09:30:00Z,2024-01-02,2024-01-02T09:30:15-05:00,,Infinity" + NL
            + "2024-01-03T00:00:00,2024-01-03,2024-01-03T00:00:00+00:00,1.25,-Infinity" + NL);
    }

    [TestMethod]
    public void ToStringOut_AutoDateTimeOffset_FormatsToTheMinute()
    {
        ValueProbe[] source = [
            new(new DateTime(2024, 1, 2), new DateOnly(2024, 1, 2), new DateTimeOffset(2024, 1, 2, 9, 30, 0, TimeSpan.FromHours(-5)), 1, 2),
            new(new DateTime(2024, 1, 3), new DateOnly(2024, 1, 3), new DateTimeOffset(2024, 1, 3, 9, 45, 0, TimeSpan.FromHours(-5)), 1, 2)
        ];

        Dictionary<string, string> args = new() { { "DateTimeOffset", "auto" } };

        source.ToStringOut(args).Should().Contain("2024-01-02 09:30 ").And.Contain("2024-01-03 09:45 ");
    }

    [TestMethod]
    public void ToStringOut_CsvProbes_QuotesAndBlanksNullAndNaN()
    {
        string sut = Probes.ToStringOut(OutType.Csv);

        // hidden and obsolete members are left out, as in the table
        string expected
            = "Timestamp,Label,Score,Signal" + NL
            + "2024-01-02T00:00:00,plain,1.5,BullSignal" + NL
            + "2024-01-03T00:00:00,\"comma, \"\"quoted\"\"\nline\",,None" + NL
            + "2024-01-04T00:00:00,,,BearSignal" + NL
            + "2024-01-05T09:30:15.25,\"carriage\rreturn\",0.30000000000000004,None" + NL;

        sut.Should().Be(expected);
    }

    [TestMethod]
    public void ToStringOut_Csv_UsesTableColumns()
    {
        AssertTableColumns(Bars);
        AssertTableColumns(Bars.ToSmaAnalysis(10));
        AssertTableColumns(Bars.ToUlcerIndex());

        Bars.ToSmaAnalysis(10).ToStringOut(OutType.Csv).Should().StartWith("Timestamp,Mad,Mse,Mape,Sma" + NL);
        Bars.ToUlcerIndex().ToStringOut(OutType.Csv).Should().StartWith("Timestamp,UlcerIndex" + NL);
    }

    [TestMethod]
    public void ToStringOut_CsvCandleResults_LeavesOutCandleColumn()
    {
        IReadOnlyList<CandleResult> source = Bars.ToMarubozu();

        string[] lines = source.ToStringOut(OutType.Csv).Split(NL);

        lines[0].Should().Be("Timestamp,Price,Match");
        lines[..^1].Should().AllSatisfy(static line => line.Split(',').Should().HaveCount(3));
        source.Should().Contain(static r => r.Match != Match.None && r.Price != null);

        // the table still shows it
        source.ToStringOut(limitQty: 1).Split(NL)[0].Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Should().Contain("Candle");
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
    public void ToStringOut_Json_MatchesIndicatorJsonContext()
    {
        IReadOnlyList<EmaResult> ema = Bars.ToEma(20);
        IReadOnlyList<CandleResult> marubozu = Bars.ToMarubozu();
        IReadOnlyList<SmaAnalysisResult> smaAnalysis = Bars.ToSmaAnalysis(10);
        IReadOnlyList<UlcerIndexResult> ulcer = Bars.ToUlcerIndex();

        Bars.ToStringOut(OutType.Json).Should().Be(
            JsonSerializer.Serialize(Bars, IndicatorJsonContext.Default.IReadOnlyListBar));

        ema.ToStringOut(OutType.Json).Should().Be(
            JsonSerializer.Serialize(ema, IndicatorJsonContext.Default.IReadOnlyListEmaResult));

        marubozu.ToStringOut(OutType.Json).Should().Be(
            JsonSerializer.Serialize(marubozu, IndicatorJsonContext.Default.IReadOnlyListCandleResult));

        smaAnalysis.ToStringOut(OutType.Json).Should().Be(
            JsonSerializer.Serialize(smaAnalysis, IndicatorJsonContext.Default.IReadOnlyListSmaAnalysisResult));

        ulcer.ToStringOut(OutType.Json).Should().Be(
            JsonSerializer.Serialize(ulcer, IndicatorJsonContext.Default.IReadOnlyListUlcerIndexResult));

        // a sequence that is not a list
        ema.TakeLast(3).ToStringOut(OutType.Json).Should().Be(
            JsonSerializer.Serialize(ema.TakeLast(3).ToList(), IndicatorJsonContext.Default.IReadOnlyListEmaResult));
    }

    [TestMethod]
    public void ToStringOut_JsonWithoutContextMetadata_ThrowsNotSupportedException()
        => FluentActions
            .Invoking(static () => Probes.ToStringOut(OutType.Json))
            .Should().ThrowExactly<NotSupportedException>()
            .WithMessage("*'FormatProbe'*IndicatorJsonContext*");

    [TestMethod]
    public void ToStringOut_OtherCurrentCulture_OutputUnchanged()
    {
        IReadOnlyList<EmaResult> ema = Bars.ToEma(20);
        IReadOnlyList<CandleResult> marubozu = Bars.ToMarubozu();

        string emaCsv = ema.ToStringOut(OutType.Csv);
        string marubozuCsv = marubozu.ToStringOut(OutType.Csv);
        string json = ema.ToStringOut(OutType.Json);

        InCulture("de-DE", () => {
            ema.ToStringOut(OutType.Csv).Should().Be(emaCsv);
            marubozu.ToStringOut(OutType.Csv).Should().Be(marubozuCsv);
            ema.ToStringOut(OutType.Json).Should().Be(json);
            CultureInfo.CurrentCulture.Name.Should().Be("de-DE");
        });
    }

    [TestMethod]
    public void ToStringOut_CsvLazySource_EnumeratesInCallerCulture()
    {
        static IEnumerable<FormatProbe> Lazy()
        {
            yield return new(new DateTime(2024, 1, 2), CultureInfo.CurrentCulture.Name, null, Match.None);
        }

        InCulture("de-DE", static () => Lazy().ToStringOut(OutType.Csv).Should().Be(
            "Timestamp,Label,Score,Signal" + NL + "2024-01-02T00:00:00,de-DE,,None" + NL));
    }

    [TestMethod]
    public void ToStringOut_CsvExplicitTimestamp_ReadThroughISeries()
    {
        ExplicitProbe[] source = [new(2.5)];

        source.ToStringOut(OutType.Csv).Should().Be(
            "Timestamp,Price" + NL + "2024-01-02T00:00:00,2.5" + NL);
    }

    [TestMethod]
    public void ToStringOut_CsvInterfaceSource_WritesTimestampFirst()
    {
        IReadOnlyList<IBar> source = SmallBars;

        source.ToStringOut(OutType.Csv).Should().Be(SmallBars.ToStringOut(OutType.Csv));
    }

    [TestMethod]
    public void ToStringOut_IndexerMember_IsSkipped()
    {
        IndexerProbe[] source = [new()];

        source.ToStringOut(OutType.Csv).Should().Be(
            "Timestamp,Price" + NL + "2024-01-02T00:00:00,1" + NL);

        source.ToStringOut().Split(NL)[0].Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Should().Equal("i", "Timestamp", "Price");
    }

    [TestMethod]
    public void ToStringOut_CsvHalfNaN_IsEmptyField()
    {
        HalfProbe[] source = [new(Half.NaN), new((Half)1.5f)];

        source.ToStringOut(OutType.Csv).Should().Be(
            "Timestamp,Small" + NL
            + "2024-01-02T00:00:00," + NL
            + "2024-01-02T00:00:00,1.5" + NL);
    }

    [TestMethod]
    public void ToStringOut_EmptySource_WritesHeaderOrEmptyArray()
    {
        Probes.Take(0).ToStringOut(OutType.Csv).Should().Be("Timestamp,Label,Score,Signal" + NL);
        Array.Empty<EmaResult>().ToStringOut(OutType.Json).Should().Be("[]");
    }

    [TestMethod]
    public void ToStringOut_FixedWidth_MatchesTable()
        => Bars.ToEma(20).ToStringOut(OutType.FixedWidth).Should().Be(Bars.ToEma(20).ToStringOut());

    [TestMethod]
    public void ToCsvAndToJson_MatchOutTypes()
    {
        IReadOnlyList<EmaResult> source = Bars.ToEma(20);

        source.ToCsv().Should().Be(source.ToStringOut(OutType.Csv));
        source.ToJson().Should().Be(source.ToStringOut(OutType.Json));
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
            .Invoking(static () => ((IEnumerable<FormatProbe>)null!).ToStringOut(OutType.Csv))
            .Should().ThrowExactly<ArgumentNullException>();

    private static void AssertTableColumns<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)] T>(
        IReadOnlyList<T> source)
        where T : ISeries
    {
        string[] table = source.ToStringOut(limitQty: 1)
            .Split(NL)[0]
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)[1..]; // without the index column

        source.ToStringOut(OutType.Csv).Split(NL)[0].Split(',').Should().Equal(table);
    }

    private static void InCulture(string name, Action action)
    {
        CultureInfo original = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(name);
            action();
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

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

    private sealed record ValueProbe(
        DateTime Timestamp,
        DateOnly Day,
        DateTimeOffset At,
        float Ratio,
        double Score) : ISeries;

    private sealed class HalfProbe(Half small) : ISeries
    {
        public DateTime Timestamp { get; } = new(2024, 1, 2);

        public Half Small { get; } = small;
    }

    private sealed record FormatProbe(
        DateTime Timestamp,
        string? Label,
        double? Score,
        Match Signal) : ISeries
    {
        [JsonIgnore]
        public double Hidden => Score ?? 0;

        [Obsolete("Test member.")]
        public double Legacy => Score ?? 0;
    }
}
