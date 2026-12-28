namespace Catalogging;

/// <summary>
/// Test class for Alligator catalog functionality.
/// </summary>
[TestClass]
public class AlligatorCatalogTests : TestBase
{
    [TestMethod]
    public void AlligatorSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Alligator.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Williams Alligator");
        listing.Uiid.Should().Be("ALLIGATOR");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToAlligator");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(6);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "jawPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "jawOffset");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "teethPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "teethOffset");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lipsPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lipsOffset");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(3);

        IndicatorResult jawResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Jaw").Subject;
        jawResult.DisplayName.Should().Be("Jaw");
        jawResult.IsReusable.Should().Be(false);
        IndicatorResult teethResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Teeth").Subject;
        teethResult1.DisplayName.Should().Be("Teeth");
        teethResult1.IsReusable.Should().Be(false);
        IndicatorResult lipsResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "Lips").Subject;
        lipsResult2.DisplayName.Should().Be("Lips");
        lipsResult2.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void AlligatorStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Alligator.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Williams Alligator");
        listing.Uiid.Should().Be("ALLIGATOR");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToAlligatorHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(6);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "jawPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "jawOffset");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "teethPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "teethOffset");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lipsPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lipsOffset");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(3);

        IndicatorResult jawResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Jaw").Subject;
        jawResult.DisplayName.Should().Be("Jaw");
        jawResult.IsReusable.Should().Be(false);
        IndicatorResult teethResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Teeth").Subject;
        teethResult1.DisplayName.Should().Be("Teeth");
        teethResult1.IsReusable.Should().Be(false);
        IndicatorResult lipsResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "Lips").Subject;
        lipsResult2.DisplayName.Should().Be("Lips");
        lipsResult2.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void AlligatorBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Alligator.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Williams Alligator");
        listing.Uiid.Should().Be("ALLIGATOR");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.PriceTrend);
        listing.MethodName.Should().Be("ToAlligatorList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(6);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "jawPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "jawOffset");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "teethPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "teethOffset");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lipsPeriods");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lipsOffset");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(3);

        IndicatorResult jawResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Jaw").Subject;
        jawResult.DisplayName.Should().Be("Jaw");
        jawResult.IsReusable.Should().Be(false);
        IndicatorResult teethResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "Teeth").Subject;
        teethResult1.DisplayName.Should().Be("Teeth");
        teethResult1.IsReusable.Should().Be(false);
        IndicatorResult lipsResult2 = listing.Results.Should().ContainSingle(static r => r.DataName == "Lips").Subject;
        lipsResult2.DisplayName.Should().Be("Lips");
        lipsResult2.IsReusable.Should().Be(false);
    }
}
