namespace Catalogging;

/// <summary>
/// Test class for Trix catalog functionality.
/// </summary>
[TestClass]
public class TrixCatalogTests : TestBase
{
    [TestMethod]
    public void TrixSeries_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Trix.SeriesListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Triple Exponential Moving Average Oscillator");
        listing.Uiid.Should().Be("TRIX");
        listing.Style.Should().Be(Style.Series);
        listing.Category.Should().Be(Category.Oscillator);
        listing.MethodName.Should().Be("ToTrix");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult trixResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Trix").Subject;
        trixResult.DisplayName.Should().Be("TRIX");
        trixResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void TrixBuffer_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Trix.BufferListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Triple Exponential Moving Average Oscillator");
        listing.Uiid.Should().Be("TRIX");
        listing.Style.Should().Be(Style.Buffer);
        listing.Category.Should().Be(Category.Oscillator);
        listing.MethodName.Should().Be("ToTrixList");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult trixResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Trix").Subject;
        trixResult.DisplayName.Should().Be("TRIX");
        trixResult.IsReusable.Should().Be(true);
    }

    [TestMethod]
    public void TrixStream_InCatalog_ReturnsAllVariants()
    {
        // Act
        IndicatorListing listing = Trix.StreamListing;

        // Assert
        listing.Should().NotBeNull();
        listing.Name.Should().Be("Triple Exponential Moving Average Oscillator");
        listing.Uiid.Should().Be("TRIX");
        listing.Style.Should().Be(Style.Stream);
        listing.Category.Should().Be(Category.Oscillator);
        listing.MethodName.Should().Be("ToTrixHub");

        listing.Parameters.Should().NotBeNull();
        listing.Parameters.Should().HaveCount(1);

        listing.Parameters.Should().ContainSingle(static p => p.ParameterName == "lookbackPeriods");

        listing.Results.Should().NotBeNull();
        listing.Results.Should().HaveCount(1);

        IndicatorResult trixResult = listing.Results.Should().ContainSingle(static r => r.DataName == "Trix").Subject;
        trixResult.DisplayName.Should().Be("TRIX");
        trixResult.IsReusable.Should().Be(true);
    }
}
