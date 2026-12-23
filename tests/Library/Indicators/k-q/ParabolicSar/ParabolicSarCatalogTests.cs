namespace Catalogging;

/// <summary>
/// Test class for ParabolicSar catalog functionality.
/// </summary>
[TestClass]
public class ParabolicSarCatalogTests : TestBase
{
    [TestMethod]
    public void ParabolicSarSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = ParabolicSar.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Parabolic SAR");
        listing.Uiid.Should().Be("PSAR");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.StopAndReverse);
        listing.MethodName.Should().Be("ToParabolicSar");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "accelerationStep");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "maxAccelerationFactor");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);

        IndicatorResult sarResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Sar").Subject;
        sarResult.DisplayName.Should().Be("Parabolic SAR");
        sarResult.IsReusable.Should().Be(true);
        IndicatorResult isreversalResult1 = listing.Results.Should().ContainSingle(static r => r.DataName == "IsReversal").Subject;
        isreversalResult1.DisplayName.Should().Be("Is Reversal");
        isreversalResult1.IsReusable.Should().Be(false);
    }

    [TestMethod]
    public void ParabolicSarBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = ParabolicSar.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Parabolic SAR");
        listing.Uiid.Should().Be("PSAR");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.StopAndReverse);
        listing.MethodName.Should().Be("ToParabolicSarList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(2);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "accelerationStep");
        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "maxAccelerationFactor");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(2);

        IndicatorResult sarResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Sar").Subject;
        sarResult.DisplayName.Should().Be("Parabolic SAR");
        sarResult.IsReusable.Should().Be(true);
        IndicatorResult isreversalResult = listing.Results.Should().ContainSingle(static r => r.DataName == "IsReversal").Subject;
        isreversalResult.DisplayName.Should().Be("Is Reversal");
        isreversalResult.IsReusable.Should().Be(false);
    }
}
