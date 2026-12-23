namespace Catalogging;

/// <summary>
/// Tests for <see cref="CatalogListingBuilder"/> covering happy paths and validation:
/// - building a valid listing with params/results
/// - adding standard H/L/C results helper
/// - required fields (name/id/results)
/// - duplicate parameters/results handling
/// - multiple non-reusable results support
/// - inheriting a base listing copies every member, without sharing it
/// - chart panes must match a result pane and describe a possible axis
/// </summary>
[TestClass]
public class CatalogListingBuilderTests : TestBase
{
    [TestMethod]
    public void CreateValidListings()
    {
        // Arrange & Act
        IndicatorListing listing = new CatalogListingBuilder()
            .WithName("Test Indicator")
            .WithId("TEST")
            .WithStyle(Style.Series)
            .WithCategory(Category.MovingAverage)
            .AddParameter<int>("lookbackPeriods", "Lookback Period",
                description: "Test description", isRequired: true)
            .AddResult("TestResult", "Test Result", IndicatorResult.PricePane, ResultType.Default, isReusable: true)
            .Build();        // Assert
        listing.Name.Should().Be("Test Indicator");
        listing.Uiid.Should().Be("TEST");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.MovingAverage);

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);
        IndicatorParam param = listing.Parameters[0];
        param.ParameterName.Should().Be("lookbackPeriods");
        param.DisplayName.Should().Be("Lookback Period");
        param.Description.Should().Be("Test description");
        param.DataType.Should().Be("Int32");
        param.IsRequired.Should().BeTrue();

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);
        IndicatorResult result = listing.Results[0];
        result.DataName.Should().Be("TestResult");
        result.DisplayName.Should().Be("Test Result");
        result.DataType.Should().Be(ResultType.Default);
        result.IsReusable.Should().BeTrue();
    }

    [TestMethod]
    public void AddPriceHlcResult()
    {
        // Arrange & Act
        IndicatorListing listing = new CatalogListingBuilder()
            .WithName("Test Indicator")
            .WithId("TEST")
            .WithStyle(Style.Series)
            .WithCategory(Category.MovingAverage)
            .AddResult("TestResult", "Test Result", IndicatorResult.PricePane, ResultType.Default, isReusable: true)
            .AddPriceHlcResult()
            .Build();

        // Assert
        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(4);
        listing.Results[0].DataName.Should().Be("TestResult");
        listing.Results[1].DataName.Should().Be("High");
        listing.Results[2].DataName.Should().Be("Low");
        listing.Results[3].DataName.Should().Be("Close");
    }

    [TestMethod]
    public void MissingName() =>
        // Arrange & Act & Assert
        Assert.ThrowsExactly<InvalidOperationException>(
            static () => new CatalogListingBuilder()
                .WithId("TEST")
                .WithStyle(Style.Series)
                .WithCategory(Category.MovingAverage)
                .AddResult("TestResult", "Test Result", IndicatorResult.PricePane, ResultType.Default, isReusable: true)
                .Build());

    [TestMethod]
    public void MissingId() =>
        // Arrange & Act & Assert
        Assert.ThrowsExactly<InvalidOperationException>(
            static () => new CatalogListingBuilder()
                .WithName("Test Indicator")
                .WithStyle(Style.Series)
                .WithCategory(Category.MovingAverage)
                .AddResult("TestResult", "Test Result", IndicatorResult.PricePane, ResultType.Default, isReusable: true)
                .Build());

    [TestMethod]
    public void MissingResults() =>
        // Arrange & Act & Assert
        Assert.ThrowsExactly<InvalidOperationException>(
            static () => new CatalogListingBuilder()
                .WithName("Test Indicator")
                .WithId("TEST")
                .WithStyle(Style.Series)
                .WithCategory(Category.MovingAverage)
                .Build());

    [TestMethod]
    public void DuplicateParameters() =>
        // Arrange & Act & Assert
        Assert.ThrowsExactly<InvalidOperationException>(
            static () => new CatalogListingBuilder()
                .WithName("Test Indicator")
                .WithId("TEST")
                .WithStyle(Style.Series)
                .WithCategory(Category.MovingAverage)
                .AddParameter<int>("param", "Parameter 1")
                .AddParameter<string>("param", "Parameter 2")
                .AddResult("TestResult", "Test Result", IndicatorResult.PricePane, ResultType.Default, isReusable: true)
                .Build());

    [TestMethod]
    public void DuplicateResults() =>
        // Arrange & Act & Assert
        Assert.ThrowsExactly<InvalidOperationException>(
            static () => new CatalogListingBuilder()
                .WithName("Test Indicator")
                .WithId("TEST")
                .WithStyle(Style.Series)
                .WithCategory(Category.MovingAverage)
                .AddResult("result", "Result 1", IndicatorResult.PricePane, ResultType.Default, isReusable: true)
                .AddResult("result", "Result 2", IndicatorResult.PricePane, ResultType.Default)
                .Build());

    [TestMethod]
    public void MultipleResultsNoneReusable()
    {
        // Arrange & Act
        IndicatorListing result = new CatalogListingBuilder()
            .WithName("Test Indicator")
            .WithId("TEST")
            .WithStyle(Style.Series)
            .WithCategory(Category.MovingAverage)
            .AddResult("result1", "Result 1", IndicatorResult.PricePane, ResultType.Default)
            .AddResult("result2", "Result 2", IndicatorResult.PricePane, ResultType.Default)
            .Build();

        // Assert - This should now be valid for ISeries models
        result.Should().NotBeNull();
        result.Results.Should().HaveCount(2);
        result.Results.Should().AllSatisfy(static r => r.IsReusable.Should().BeFalse());
    }

    [TestMethod]
    public void InheritedListingCopiesEveryMember()
    {
        IndicatorListing common = new CatalogListingBuilder()
            .WithName("Test Indicator")
            .WithId("TEST")
            .WithCategory(Category.PriceTrend)
            .AddParameter<int>("lookbackPeriods", "Lookback Period", "Test description",
                isRequired: true, defaultValue: 14, minimum: 1, maximum: 250)
            .AddEnumParameter<EndType>("endType", "End Type", defaultValue: EndType.HighLow)
            .AddResult("TestResult", "Test Result", IndicatorResult.PricePane, ResultType.Channel, isReusable: true)
            .Build();

        IndicatorListing series = new CatalogListingBuilder(common)
            .WithStyle(Style.Series)
            .WithMethodName(typeof(Ema), "ToTest")
            .Build();

        series.Parameters.Should().BeEquivalentTo(common.Parameters);
        series.Results.Should().BeEquivalentTo(common.Results);

        series.Parameters.Should().NotBeNull();
        common.Parameters.Should().NotBeNull();
        series.Parameters[1].EnumOptions.Should()
            .NotBeSameAs(common.Parameters[1].EnumOptions);
    }

    [TestMethod]
    public void PaneIsBuiltAndInherited()
    {
        IndicatorListing common = BuildWithPane(static b => b.WithPane("Osc", 0, 100, 70, 30));

        IndicatorListing series = new CatalogListingBuilder(common)
            .WithStyle(Style.Series)
            .Build();

        IndicatorPane pane = series.Panes.Should().ContainSingle().Subject;
        pane.Name.Should().Be("Osc");
        pane.Minimum.Should().Be(0);
        pane.Maximum.Should().Be(100);
        pane.Thresholds.Should().Equal(70, 30);
    }

    [TestMethod]
    public void PaneWithOnlyThresholds_AutoscalesItsAxis()
    {
        IndicatorPane pane = BuildWithPane(static b => b.WithPane("Osc", null, null, 0))
            .Panes.Should().ContainSingle().Subject;

        pane.Minimum.Should().BeNull();
        pane.Maximum.Should().BeNull();
        pane.Thresholds.Should().Equal(0);
    }

    [TestMethod]
    public void OneSidedRange_ChecksOnlyTheSetBound()
    {
        BuildWithPane(static b => b.WithPane("Osc", 0, null, 150))
            .Panes.Should().ContainSingle().Subject.Maximum.Should().BeNull();

        Assert.ThrowsExactly<InvalidOperationException>(
            static () => BuildWithPane(static b => b.WithPane("Osc", 0, null, -1)));
    }

    [TestMethod]
    public void ThresholdOnBound_IsAccepted()
    {
        IndicatorPane pane = BuildWithPane(static b => b.WithPane("Osc", 0, 100, 0, 100))
            .Panes.Should().ContainSingle().Subject;
        pane.Thresholds.Should().Equal(0d, 100d);
    }

    [TestMethod]
    public void NoPanes_LeavesPanesNull()
        => BuildWithPane(static b => b).Panes.Should().BeNull();

    public static IEnumerable<object[]> InvalidPanes =>
    [
        ["name matches no result pane", "Unknown", 0d, 100d, 50d],
        ["price pane", IndicatorResult.PricePane, 0d, 100d, 50d],
        ["minimum above maximum", "Osc", 100d, 0d, 50d],
        ["minimum equals maximum", "Osc", 50d, 50d, 50d],
        ["threshold above range", "Osc", 0d, 100d, 150d],
        ["threshold below range", "Osc", 0d, 100d, -1d],
        ["NaN minimum", "Osc", double.NaN, 100d, 50d],
        ["NaN maximum", "Osc", 0d, double.NaN, 50d],
        ["NaN threshold", "Osc", 0d, 100d, double.NaN],
        ["infinite maximum", "Osc", 0d, double.PositiveInfinity, 50d],
        ["infinite minimum", "Osc", double.NegativeInfinity, 100d, 50d],
        ["infinite threshold", "Osc", 0d, 100d, double.PositiveInfinity],
    ];

    [TestMethod]
    [DynamicData(nameof(InvalidPanes))]
    public void InvalidPane_Throws(string because, string name, double minimum, double maximum, double threshold)
    {
        Action act = () => BuildWithPane(b => b.WithPane(name, minimum, maximum, threshold));
        act.Should().ThrowExactly<InvalidOperationException>(because);
    }

    [TestMethod]
    public void DuplicatePane_Throws()
        => Assert.ThrowsExactly<InvalidOperationException>(
            static () => BuildWithPane(static b => b
                .WithPane("Osc", 0, 100)
                .WithPane("Osc", 0, 100)));

    [TestMethod]
    public void EmptyPane_Throws()
        => Assert.ThrowsExactly<InvalidOperationException>(
            static () => BuildWithPane(static b => b.WithPane("Osc", null, null)));

    private static IndicatorListing BuildWithPane(
        Func<CatalogListingBuilder, CatalogListingBuilder> addPanes)
        => addPanes(new CatalogListingBuilder()
                .WithName("Test Indicator")
                .WithId("TEST")
                .WithCategory(Category.Oscillator)
                .AddResult("Line", "Line", IndicatorResult.PricePane)
                .AddResult("Osc", "Oscillator", "Osc", ResultType.Default, isReusable: true))
            .Build();
}
