namespace Catalogging;

/// <summary>
/// Test class for ElderRay catalog functionality.
/// </summary>
[TestClass]
public class ElderRayCatalogTests : TestBase
{
    [TestMethod]
    public void ElderRaySeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = ElderRay.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Elder-ray Index");
        listing.Uiid.Should().Be("ELDER-RAY");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToElderRay");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(4);

        IndicatorResult emaResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Ema").Subject;
        emaResult.DisplayName.Should().Be("EMA");
        emaResult.IsReusable.Should().Be(false);
        IndicatorResult bullpowerResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "BullPower").Subject;
        bullpowerResult1.DisplayName.Should().Be("Bull Power");
        bullpowerResult1.IsReusable.Should().Be(false);
        IndicatorResult bearpowerResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "BearPower").Subject;
        bearpowerResult2.DisplayName.Should().Be("Bear Power");
        bearpowerResult2.IsReusable.Should().Be(false);
        IndicatorResult valueResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "Value").Subject;
        valueResult3.DisplayName.Should().Be("Elder Ray");
        valueResult3.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void ElderRayStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = ElderRay.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Elder-ray Index");
        listing.Uiid.Should().Be("ELDER-RAY");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToElderRayHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(4);

        IndicatorResult emaResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Ema").Subject;
        emaResult.DisplayName.Should().Be("EMA");
        emaResult.IsReusable.Should().Be(false);
        IndicatorResult bullpowerResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "BullPower").Subject;
        bullpowerResult1.DisplayName.Should().Be("Bull Power");
        bullpowerResult1.IsReusable.Should().Be(false);
        IndicatorResult bearpowerResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "BearPower").Subject;
        bearpowerResult2.DisplayName.Should().Be("Bear Power");
        bearpowerResult2.IsReusable.Should().Be(false);
        IndicatorResult valueResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "Value").Subject;
        valueResult3.DisplayName.Should().Be("Elder Ray");
        valueResult3.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void ElderRayBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = ElderRay.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Elder-ray Index");
        listing.Uiid.Should().Be("ELDER-RAY");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToElderRayList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(4);

        IndicatorResult emaResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Ema").Subject;
        emaResult.DisplayName.Should().Be("EMA");
        emaResult.IsReusable.Should().Be(false);
        IndicatorResult bullpowerResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "BullPower").Subject;
        bullpowerResult1.DisplayName.Should().Be("Bull Power");
        bullpowerResult1.IsReusable.Should().Be(false);
        IndicatorResult bearpowerResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "BearPower").Subject;
        bearpowerResult2.DisplayName.Should().Be("Bear Power");
        bearpowerResult2.IsReusable.Should().Be(false);
        IndicatorResult valueResult3 = listing.Results.Should().ContainSingle(static r => r.DataName == "Value").Subject;
        valueResult3.DisplayName.Should().Be("Elder Ray");
        valueResult3.IsReusable.Should().Be(true);
    }
}
