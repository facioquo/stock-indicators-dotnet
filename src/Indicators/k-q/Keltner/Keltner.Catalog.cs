namespace FacioQuo.Stock.Indicators;

public static partial class Keltner
{
    /// <summary>
    /// KELTNER Common Base Listing
    /// </summary>
    internal static readonly IndicatorListing CommonListing =
        new CatalogListingBuilder()
            .WithName("Keltner Channels")
            .WithId("KELTNER")
            .WithCategory(Category.PriceChannel)
            .AddParameter<int>("emaPeriods", "EMA Periods", defaultValue: 20, minimum: 2, maximum: 250)
            .AddParameter<double>("multiplier", "Multiplier", defaultValue: 2.0, minimum: 0.01, maximum: 10.0)
            .AddParameter<int>("atrPeriods", "ATR Periods", defaultValue: 10, minimum: 2, maximum: 250)
            .AddResult(nameof(KeltnerResult.UpperBand), "Upper Band", IndicatorResult.PricePane, ResultType.Default)
            .AddResult(nameof(KeltnerResult.Centerline), "Centerline", IndicatorResult.PricePane, ResultType.Default)
            .AddResult(nameof(KeltnerResult.LowerBand), "Lower Band", IndicatorResult.PricePane, ResultType.Default)
            .AddResult(nameof(KeltnerResult.Width), "Width", "Width", ResultType.Default)
            .Build();

    /// <summary>
    /// KELTNER Series Listing
    /// </summary>
    internal static readonly IndicatorListing SeriesListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Series)
            .WithMethodName(typeof(Keltner), "ToKeltner")
            .Build();

    /// <summary>
    /// KELTNER Buffer Listing
    /// </summary>
    internal static readonly IndicatorListing BufferListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Buffer)
            .WithMethodName(typeof(Keltner), "ToKeltnerList")
            .Build();

    /// <summary>
    /// KELTNER Stream Listing
    /// </summary>
    internal static readonly IndicatorListing StreamListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Stream)
            .WithMethodName(typeof(Keltner), "ToKeltnerHub")
            .Build();
}
