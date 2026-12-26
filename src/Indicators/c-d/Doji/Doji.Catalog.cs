namespace FacioQuo.Stock.Indicators;

public static partial class Doji
{
    /// <summary>
    /// DOJI Common Base Listing
    /// </summary>
    internal static readonly IndicatorListing CommonListing =
        new CatalogListingBuilder()
            .WithName("Doji")
            .WithId("DOJI")
            .WithCategory(Category.CandlestickPattern)
            .AddParameter<double>("maxPriceChangePercent", "Max Price Change %", defaultValue: 0.1, minimum: 0.0, maximum: 0.5)
            .AddResult(nameof(CandleResult.Price), "Price", IndicatorResult.PricePane, ResultType.Default, isReusable: true)
            .AddResult(nameof(CandleResult.Match), "Match", null, ResultType.Default)
            .Build();

    /// <summary>
    /// DOJI Series Listing
    /// </summary>
    internal static readonly IndicatorListing SeriesListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Series)
            .WithMethodName(typeof(Doji), "ToDoji")
            .Build();

    /// <summary>
    /// DOJI Stream Listing
    /// </summary>
    internal static readonly IndicatorListing StreamListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Stream)
            .WithMethodName(typeof(Doji), "ToDojiHub")
            .Build();

    /// <summary>
    /// DOJI Buffer Listing
    /// </summary>
    internal static readonly IndicatorListing BufferListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Buffer)
            .WithMethodName(typeof(Doji), "ToDojiList")
            .Build();
}
