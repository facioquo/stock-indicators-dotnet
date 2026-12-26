namespace FacioQuo.Stock.Indicators;

public static partial class Hammer
{
    /// <summary>
    /// HAMMER Common Base Listing
    /// </summary>
    internal static readonly IndicatorListing CommonListing =
        new CatalogListingBuilder()
            .WithName("Hammer")
            .WithId("HAMMER")
            .WithCategory(Category.CandlestickPattern)
            .AddParameter<double>("minWickRatio", "Min Wick Ratio", defaultValue: 2.0, minimum: 2.0, maximum: 5.0)
            .AddParameter<double>("maxOppositeWickPercent", "Max Opposite Wick %", defaultValue: 10.0, minimum: 0.0, maximum: 20.0)
            .AddParameter<int>("trendPeriods", "Trend Periods", defaultValue: 10, minimum: 2, maximum: 250)
            .AddResult(nameof(CandleResult.Match), "Match", null, ResultType.Default, isReusable: true)
            .Build();

    /// <summary>
    /// HAMMER Series Listing
    /// </summary>
    internal static readonly IndicatorListing SeriesListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Series)
            .WithMethodName(typeof(Hammer), "ToHammer")
            .Build();

    /// <summary>
    /// HAMMER Stream Listing
    /// </summary>
    internal static readonly IndicatorListing StreamListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Stream)
            .WithMethodName(typeof(Hammer), "ToHammerHub")
            .Build();

    /// <summary>
    /// HAMMER Buffer Listing
    /// </summary>
    internal static readonly IndicatorListing BufferListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Buffer)
            .WithMethodName(typeof(Hammer), "ToHammerList")
            .Build();
}
