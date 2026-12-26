namespace FacioQuo.Stock.Indicators;

public static partial class Donchian
{
    /// <summary>
    /// DONCHIAN Common Base Listing
    /// </summary>
    internal static readonly IndicatorListing CommonListing =
        new CatalogListingBuilder()
            .WithName("Donchian Channels")
            .WithId("DONCHIAN")
            .WithCategory(Category.PriceChannel)
            .AddParameter<int>("lookbackPeriods", "Lookback Periods", defaultValue: 20, minimum: 1, maximum: 500)
            .AddResult(nameof(DonchianResult.UpperBand), "Upper Band", IndicatorResult.PricePane, ResultType.Default)
            .AddResult(nameof(DonchianResult.Centerline), "Centerline", IndicatorResult.PricePane, ResultType.Default, isReusable: true)
            .AddResult(nameof(DonchianResult.LowerBand), "Lower Band", IndicatorResult.PricePane, ResultType.Default)
            .AddResult(nameof(DonchianResult.Width), "Width", "Width", ResultType.Default)
            .Build();

    /// <summary>
    /// DONCHIAN Series Listing
    /// </summary>
    internal static readonly IndicatorListing SeriesListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Series)
            .WithMethodName(typeof(Donchian), "ToDonchian")
            .Build();

    /// <summary>
    /// DONCHIAN Stream Listing
    /// </summary>
    internal static readonly IndicatorListing StreamListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Stream)
            .WithMethodName(typeof(Donchian), "ToDonchianHub")
            .Build();

    /// <summary>
    /// DONCHIAN Buffer Listing
    /// </summary>
    internal static readonly IndicatorListing BufferListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Buffer)
            .WithMethodName(typeof(Donchian), "ToDonchianList")
            .Build();
}
