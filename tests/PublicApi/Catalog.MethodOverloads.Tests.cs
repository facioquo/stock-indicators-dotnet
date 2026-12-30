using System.Reflection;

namespace Behavioral;

/// <summary>
/// Reads and invokes a listing's indicator method the way a catalog-driven consumer
/// does, without scanning the library assembly.
/// </summary>
[TestClass]
public class CatalogMethodOverloadsTests
{
    [TestMethod]
    public void EveryListingExposesItsMethodOverloads()
    {
        foreach (IndicatorListing listing in Catalog.Get())
        {
            IReadOnlyList<MethodInfo> overloads = listing.GetMethodOverloads();

            overloads.Should().NotBeEmpty($"{listing.Uiid} ({listing.Style}) names {listing.MethodName}");
            overloads.Should().OnlyContain(m => m.Name == listing.MethodName && m.IsStatic && m.IsPublic);
        }
    }

    [TestMethod]
    public void OverloadInvokesLikeTheDirectCall()
    {
        IReadOnlyList<Bar> bars = Data.GetDefault();
        IndicatorListing? listing = Catalog.Get("EMA", Style.Series);
        listing.Should().NotBeNull();

        MethodInfo method = listing.GetMethodOverloads()
            .Single(static m => m.GetParameters()
                .Select(static p => p.ParameterType)
                .SequenceEqual([typeof(IReadOnlyList<IReusable>), typeof(int)]));

        object? result = method.Invoke(null, [bars, 20]);

        result.Should().BeEquivalentTo(bars.ToEma(20));
    }

    [TestMethod]
    public void OperatorSharedAcrossStylesResolvesToTheListingStyle()
    {
        // IndyMath's Minus names both a Series method and a stream hub method
        IndicatorListing? seriesListing = Catalog.Get("MINUS-SERIES", Style.Series);
        seriesListing.Should().NotBeNull();
        IndicatorListing? streamListing = Catalog.Get("MINUS-SERIES", Style.Stream);
        streamListing.Should().NotBeNull();

        IReadOnlyList<MethodInfo> series = seriesListing.GetMethodOverloads();
        IReadOnlyList<MethodInfo> stream = streamListing.GetMethodOverloads();

        series.Should().NotBeEmpty()
            .And.OnlyContain(static m => m.ReturnType == typeof(IReadOnlyList<MathResult>));
        stream.Should().NotBeEmpty()
            .And.OnlyContain(static m => typeof(IStreamObservable<MathResult>).IsAssignableFrom(m.ReturnType));

        // the two-series hub and the fixed-amount hub both survive the filter
        stream.Select(static m => m.ReturnType).Should().Contain([typeof(PairMathHub), typeof(ScalarMathHub)]);
    }

    [TestMethod]
    public void BufferListingResolvesOnlyBufferOverloads()
    {
        IndicatorListing? listing = Catalog.Get("EMA", Style.Buffer);
        listing.Should().NotBeNull();

        listing.GetMethodOverloads()
            .Should().NotBeEmpty()
            .And.OnlyContain(static m => m.ReturnType == typeof(EmaList));
    }

    [TestMethod]
    public void ListingWithNoOverloadOfItsStyleGetsEveryOverload()
    {
        IndicatorListing? series = Catalog.Get("EMA", Style.Series);
        series.Should().NotBeNull();

        IndicatorListing mislabeled = series with { Style = Style.Stream };

        mislabeled.GetMethodOverloads().Should().Equal(series.GetMethodOverloads());
    }

    [TestMethod]
    public void OverloadsCannotBeModifiedThroughTheResult()
    {
        IndicatorListing? listing = Catalog.Get("EMA", Style.Series);
        listing.Should().NotBeNull();

        IReadOnlyList<MethodInfo> overloads = listing.GetMethodOverloads();

        overloads.Should().NotBeAssignableTo<MethodInfo[]>();
        overloads.Should().BeAssignableTo<ICollection<MethodInfo>>()
            .Which.IsReadOnly.Should().BeTrue();
    }

    [TestMethod]
    public void ListingNamingNoMethodHasNoOverloads()
    {
        IndicatorListing? ema = Catalog.Get("EMA", Style.Series);
        ema.Should().NotBeNull();

        IndicatorListing listing = ema with { MethodName = "NoSuchMethod" };

        listing.GetMethodOverloads().Should().BeEmpty();
    }

    [TestMethod]
    public void ListingBuiltWithOnlyMethodNameResolvesThroughTheCatalog()
    {
        IndicatorListing? catalogListing = Catalog.Get("EMA", Style.Series);
        catalogListing.Should().NotBeNull();

        IndicatorListing external = new() {
            Uiid = "MY-EMA",
            Name = "My EMA",
            Category = catalogListing.Category,
            Results = catalogListing.Results,
            LegendTemplate = "My EMA",
            MethodName = "ToEma"
        };

        external.GetMethodOverloads().Should().Equal(catalogListing.GetMethodOverloads());
    }

    [TestMethod]
    public void ListingWithoutMethodHasNoOverloads()
    {
        IndicatorListing? ema = Catalog.Get("EMA", Style.Series);
        ema.Should().NotBeNull();

        IndicatorListing listing = ema with { MethodName = null };

        listing.GetMethodOverloads().Should().BeEmpty();
    }
}
