using Microsoft.VisualStudio.TestTools.UnitTesting;
using StockIndicators.Examples.Backtest;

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
            Assert.AreEqual(10m, ledger.NetGain(110));
        }

        [TestMethod]
        public void SetPosition_LosingReversal_RealizesLossOnce()
        {
            BacktestLedger ledger = new();
            ledger.SetPosition(1, 100);
            ledger.SetPosition(-1, 90);

            Assert.AreEqual(-10m, ledger.RealizedGain);
            Assert.AreEqual(-10m, ledger.NetGain(90));
        }
    }

}
