namespace Regression;

[TestClass, TestCategory("Regression")]
public class HammerRegressionTests : RegressionTestBase<CandleResult>
{
    public HammerRegressionTests() : base("hammer.standard.json") { }

    [TestMethod]
    public override void Series_AgainstBaseline_MatchesExactly() => Bars.ToHammer().IsExactly(Expected);

    [TestMethod]
    public override void Buffer_AgainstBaseline_MatchesExactly() => Bars.ToHammerList().IsExactly(Expected);

    [TestMethod]
    public override void Stream_AgainstBaseline_MatchesExactly() => BarHub.ToHammerHub().Results.IsExactly(Expected);
}
