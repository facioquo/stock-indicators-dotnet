namespace FacioQuo.Stock.Indicators;

public static partial class Ichimoku
{
    /// <summary>
    /// ICHIMOKU Common Base Listing
    /// </summary>
    internal static readonly IndicatorListing CommonListing =
        new CatalogListingBuilder()
            .WithName("Ichimoku Cloud")
            .WithId("ICHIMOKU")
            .WithCategory(Category.PriceTrend)
            .AddParameter<int>("tenkanPeriods", "Tenkan Periods", defaultValue: 9, minimum: 1, maximum: 250)
            .AddParameter<int>("kijunPeriods", "Kijun Periods", defaultValue: 26, minimum: 1, maximum: 250)
            .AddParameter<int>("senkouBPeriods", "Senkou B Periods", defaultValue: 52, minimum: 2, maximum: 250)
            .AddResult(nameof(IchimokuResult.TenkanSen), "Tenkan-sen", IndicatorResult.PricePane, ResultType.Default)
            .AddResult(nameof(IchimokuResult.KijunSen), "Kijun-sen", IndicatorResult.PricePane, ResultType.Default)
            .AddResult(nameof(IchimokuResult.SenkouSpanA), "Senkou Span A", IndicatorResult.PricePane, ResultType.Default)
            .AddResult(nameof(IchimokuResult.SenkouSpanB), "Senkou Span B", IndicatorResult.PricePane, ResultType.Default)
            .AddResult(nameof(IchimokuResult.ChikouSpan), "Chikou Span", IndicatorResult.PricePane, ResultType.Default)
            .Build();

    /// <summary>
    /// ICHIMOKU Series Listing
    /// </summary>
    internal static readonly IndicatorListing SeriesListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Series)
            .WithMethodName(typeof(Ichimoku), "ToIchimoku")
            .Build();

    /// <summary>
    /// ICHIMOKU Stream Listing
    /// </summary>
    internal static readonly IndicatorListing StreamListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Stream)
            .WithMethodName(typeof(Ichimoku), "ToIchimokuHub")
            .Build();

    /// <summary>
    /// ICHIMOKU Buffer Listing
    /// </summary>
    internal static readonly IndicatorListing BufferListing =
        new CatalogListingBuilder(CommonListing)
            .WithStyle(Style.Buffer)
            .WithMethodName(typeof(Ichimoku), "ToIchimokuList")
            .Build();
}
