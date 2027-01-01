namespace StockIndicators.Examples.Backtest
{
    public sealed class BacktestLedger
    {
        private decimal entryPrice;

        public decimal PositionQuantity { get; private set; }
        public decimal RealizedGain { get; private set; }

        public void SetPosition(decimal quantity, decimal price)
        {
            RealizedGain += PositionQuantity * (price - entryPrice);
            PositionQuantity = quantity;
            entryPrice = price;
        }

        public decimal NetGain(decimal markPrice)
        {
            return RealizedGain + (PositionQuantity * (markPrice - entryPrice));
        }
    }
}
