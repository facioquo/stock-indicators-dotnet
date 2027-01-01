using Custom.Stock.Indicators;
using FacioQuo.Stock.Indicators;

[assembly: DoNotParallelize]

namespace CustomIndicatorsTests
{

    [TestClass]
    public class CustomIndicatorTests
    {
        private static readonly IReadOnlyList<Bar> Bars =
        [
            new(new DateTime(2026, 1, 2), 90, 110, 80, 100, 1000),
        new(new DateTime(2026, 1, 30), 100, 120, 70, 90, 1200),
        new(new DateTime(2026, 2, 2), 95, 105, 85, 100, 900)
        ];

        [TestMethod]
        public void ToExtendedPivotPoints_CompletedWindow_ReturnsFiveLevels()
        {
            ExtendedPivotPointsResult result = Bars.ToExtendedPivotPoints()[2];

            AssertLevel(213.33333333333334, result.R5);
            AssertLevel(190d, result.R4);
            AssertLevel(166.66666666666666, result.R3);
            AssertLevel(143.33333333333331, result.R2);
            AssertLevel(116.66666666666666, result.R1);
            AssertLevel(93.333333333333329, result.PP);
            AssertLevel(66.666666666666657, result.S1);
            AssertLevel(43.333333333333329, result.S2);
            AssertLevel(16.666666666666657, result.S3);
            AssertLevel(-10d, result.S4);
            AssertLevel(-36.666666666666657, result.S5);
        }

        private static void AssertLevel(double expected, double? actual)
        {
            Assert.IsNotNull(actual);
            Assert.AreEqual(expected, actual.Value, 1e-12);
        }

        [TestMethod]
        public void ToExtendedPivotPoints_FirstWindow_ReturnsNullLevels()
        {
            ExtendedPivotPointsResult result = Bars.ToExtendedPivotPoints()[0];

            Assert.IsNull(result.PP);
            Assert.IsNull(result.R5);
            Assert.IsNull(result.S5);
        }

        [TestMethod]
        public void ToAtrWma_ZeroAtr_ReturnsNullInsteadOfInfinity()
        {
            IReadOnlyList<Bar> flatBars =
            [
                new(new DateTime(2026, 1, 1), 10, 10, 10, 10, 0),
            new(new DateTime(2026, 1, 2), 10, 10, 10, 10, 0),
            new(new DateTime(2026, 1, 3), 10, 10, 10, 10, 0)
            ];

            AtrWmaResult result = flatBars.ToAtrWma(2)[2];

            Assert.IsNull(result.AtrWma);
        }

        [TestMethod]
        public void ToAtrWma_WarmupPeriod_ReturnsValuesAfterWarmup()
        {
            IReadOnlyList<Bar> varyingBars =
            [
                new(new DateTime(2026, 1, 1), 9, 11, 8, 10, 100),
                new(new DateTime(2026, 1, 2), 10, 13, 9, 12, 100),
                new(new DateTime(2026, 1, 3), 12, 15, 11, 14, 100),
                new(new DateTime(2026, 1, 4), 14, 16, 12, 15, 100),
                new(new DateTime(2026, 1, 5), 15, 18, 13, 17, 100)
            ];

            IReadOnlyList<AtrWmaResult> results = varyingBars.ToAtrWma(2);

            Assert.IsNull(results[0].AtrWma);
            Assert.IsNull(results[1].AtrWma);
            Assert.IsNotNull(results[^1].AtrWma);
        }

        [TestMethod]
        public void ToAtrWma_InvalidLookback_ThrowsArgumentOutOfRangeException()
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Bars.ToAtrWma(1));
        }
    }

}
