namespace Regression;

[TestClass, TestCategory("Regression")]
public class InvertedHammerRegressionTests : RegressionTestBase<CandleResult>
{
    public InvertedHammerRegressionTests() : base("inverted-hammer.standard.json") { }

    [TestMethod]
    public override void Series_AgainstBaseline_MatchesExactly() => Bars.ToInvertedHammer().IsExactly(Expected);

    [TestMethod]
    public override void Buffer_AgainstBaseline_MatchesExactly() => Bars.ToInvertedHammerList().IsExactly(Expected);

    [TestMethod]
    public override void Stream_AgainstBaseline_MatchesExactly() => BarHub.ToInvertedHammerHub().Results.IsExactly(Expected);
}
