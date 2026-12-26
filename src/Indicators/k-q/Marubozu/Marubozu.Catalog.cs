namespace FacioQuo.Stock.Indicators;

public static partial class Marubozu
{
    /// <summary>
    /// MARUBOZU Common Base Listing
    /// </summary>
    internal static readonly IndicatorListing CommonListing =
        new CatalogListingBuilder()
            .WithName("Marubozu")
            .WithId("MARUBOZU")
            .WithCategory(Category.CandlestickPattern)
            .AddParameter<double>("minBodyPercent", "Min Body %", defaultValue: 95.0, minimum: 80.0, maximum: 100.0) // Default from C# method signature
            .AddResult(nameof(CandleResult.Price), "Price", IndicatorResult.PricePane, ResultType.Default, isReusable: true)
            .AddResult(nameof(CandleResult.Match), "Match", null, ResultType.Default)
            .Build();

    /// <summary>
    /// MARUBOZU Series Listing
    /// </summary>
    internal static readonly IndicatorListing SeriesListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Series)
            .WithMethodName(typeof(Marubozu), "ToMarubozu")
            .Build();

    /// <summary>
    /// MARUBOZU Stream Listing
    /// </summary>
    internal static readonly IndicatorListing StreamListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Stream)
            .WithMethodName(typeof(Marubozu), "ToMarubozuHub")
            .Build();

    /// <summary>
    /// MARUBOZU Buffer Listing
    /// </summary>
    internal static readonly IndicatorListing BufferListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Buffer)
            .WithMethodName(typeof(Marubozu), "ToMarubozuList")
            .Build();
}
