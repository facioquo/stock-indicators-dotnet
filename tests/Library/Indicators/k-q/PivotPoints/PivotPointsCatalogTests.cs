namespace Catalogging;

/// <summary>
/// Test class for PivotPoints catalog functionality.
/// </summary>
[TestClass]
public class PivotPointsCatalogTests : TestBase
{
    [TestMethod]
    public void PivotPointsSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = PivotPoints.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Pivot Points");
        listing.Uiid.Should().Be("PIVOT-POINTS");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceChannel);
        listing.MethodName.Should().Be("ToPivotPoints");

        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "windowSize");

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "pointType");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(7);

        IndicatorResult r3Result = listing.Results.Should().ContainSingle(static r => r.DataName == "R3").Subject;
        r3Result.DisplayName.Should().Be("Resistance 3");
        r3Result.IsReusable.Should().Be(false);
        IndicatorResult r2Result1 = listing.Results.Should().ContainSingle(static r => r.DataName == "R2").Subject;
        r2Result1.DisplayName.Should().Be("Resistance 2");
        r2Result1.IsReusable.Should().Be(false);
        IndicatorResult r1Result2 = listing.Results.Should().ContainSingle(static r => r.DataName == "R1").Subject;
        r1Result2.DisplayName.Should().Be("Resistance 1");
        r1Result2.IsReusable.Should().Be(false);
        IndicatorResult ppResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "PP").Subject;
        ppResult3.DisplayName.Should().Be("Pivot Point");
        ppResult3.IsReusable.Should().Be(true);
        IndicatorResult s1Result4 = listing.Results.Should().ContainSingle(static r => r.DataName == "S1").Subject;
        s1Result4.DisplayName.Should().Be("Support 1");
        s1Result4.IsReusable.Should().Be(false);
        IndicatorResult s2Result5 = listing.Results.Should().ContainSingle(static r => r.DataName == "S2").Subject;
        s2Result5.DisplayName.Should().Be("Support 2");
        s2Result5.IsReusable.Should().Be(false);
        IndicatorResult s3Result6 = listing.Results.Should().ContainSingle(static r => r.DataName == "S3").Subject;
        s3Result6.DisplayName.Should().Be("Support 3");
        s3Result6.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void PivotPointsBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = PivotPoints.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Pivot Points");
        listing.Uiid.Should().Be("PIVOT-POINTS");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.PriceChannel);
        listing.MethodName.Should().Be("ToPivotPointsList");

        listing.Parameters.Should().HaveCount(2);
        listing.Parameters.Should().NotBeNull();

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "windowSize");

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "pointType");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(7);

        IndicatorResult ppResult = listing.Results.Should().ContainSingle(static r => r.DataName == "PP").Subject;
        ppResult.DisplayName.Should().Be("Pivot Point");
        ppResult.IsReusable.Should().Be(true);
    }
}
