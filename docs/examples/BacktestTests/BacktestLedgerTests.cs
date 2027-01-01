using Microsoft.VisualStudio.TestTools.UnitTesting;
using StockIndicators.Examples.Backtest;

[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]

namespace BacktestTests
{

    [TestClass]
    public sealed class BacktestLedgerTests
    {
        [TestMethod]
        public void SetPosition_ProfitableReversal_RealizesGainOnce()
        {
            BacktestLedger ledger = new();
            ledger.SetPosition(1, 100);
            ledger.SetPosition(-1, 110);

            Assert.AreEqual(10m, ledger.RealizedGain);
            Assert.AreEqual(15m, ledger.NetGain(105));
        }

        [TestMethod]
        public void SetPosition_LosingReversal_RealizesLossOnce()
        {
            BacktestLedger ledger = new();
            ledger.SetPosition(1, 100);
            ledger.SetPosition(-1, 90);

            Assert.AreEqual(-10m, ledger.RealizedGain);
            Assert.AreEqual(-5m, ledger.NetGain(85));
        }
    }

}
