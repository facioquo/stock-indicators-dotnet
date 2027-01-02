namespace FacioQuo.Stock.Indicators;

public static partial class Atr
{
    /// <summary>
    /// Calculates the Average True Range (ATR) incrementally.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="high">High price of the current period.</param>
    /// <param name="low">Low price of the current period.</param>
    /// <param name="prevClose">Close price of the previous period.</param>
    /// <param name="prevAtr">ATR value of the previous period.</param>
    /// <returns>ATR value for the current period.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double Increment(
        int lookbackPeriods,
        double high,
        double low,
        double prevClose,
        double prevAtr)
    {
        double tr = Tr.Increment(high, low, prevClose);
        return Smma.Increment(lookbackPeriods, prevAtr, tr);
    }

    /// <summary>
    /// Calculates the Average True Range (ATR) incrementally for a given bar.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="bar">Current bar.</param>
    /// <param name="prevClose">Close price of the previous period.</param>
    /// <param name="prevAtr">ATR value of the previous period.</param>
    /// <returns>An <see cref="AtrResult"/> containing the ATR values for the current period.</returns>
    public static AtrResult Increment(
        int lookbackPeriods,
        IBar bar,
        double prevClose,
        double? prevAtr)
    {
        ArgumentNullException.ThrowIfNull(bar);

        double high = (double)bar.High;
        double low = (double)bar.Low;
        double close = (double)bar.Close;

        double tr = Tr.Increment(high, low, prevClose);
        double atr = Smma.Increment(lookbackPeriods, prevAtr ?? double.NaN, tr);
        double atrp = close == 0 ? double.NaN : atr / close * 100;

        return new AtrResult(
            bar.Timestamp,
            tr,
            atr.NaN2Null(),
            atrp.NaN2Null());
    }

    /// <summary>
    /// Calculates the ATR of bar <paramref name="i"/> from cached bars: Wilder's step from
    /// <paramref name="prevAtr"/>, or the average of the last <paramref name="lookbackPeriods"/>
    /// true ranges while <paramref name="prevAtr"/> is NaN.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="bars">Cached bars, with at least <paramref name="lookbackPeriods"/> before <paramref name="i"/>.</param>
    /// <param name="i">Index of the current bar.</param>
    /// <param name="prevAtr">ATR of the prior bar, or NaN to re/initialize.</param>
    /// <returns>ATR value for the current bar.</returns>
    internal static double Increment(
        int lookbackPeriods,
        IReadOnlyList<IBar> bars,
        int i,
        double prevAtr)
    {
        if (!double.IsNaN(prevAtr))
        {
            IBar bar = bars[i];
            return Increment(
                lookbackPeriods, (double)bar.High, (double)bar.Low, (double)bars[i - 1].Close, prevAtr);
        }

        double sumTr = 0;

        for (int p = i - lookbackPeriods + 1; p <= i; p++)
        {
            sumTr += Tr.Increment(
                (double)bars[p].High,
                (double)bars[p].Low,
                (double)bars[p - 1].Close);
        }

        return sumTr / lookbackPeriods;
    }

    /// <summary>
    /// Calculates a band a distance below a price. Any distance above 0 puts it below the price,
    /// also where the subtraction rounds to the price itself, so that a close at the price never
    /// counts as reaching the band.
    /// </summary>
    /// <param name="price">Price the band trails.</param>
    /// <param name="distance">ATR times its multiplier.</param>
    /// <returns>The band, or the price when <paramref name="distance"/> is 0.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static double BandBelow(double price, double distance)
    {
        double band = price - distance;
        return band == price && distance > 0 ? Math.BitDecrement(price) : band;
    }

    /// <summary>
    /// Validates the parameters for the Average True Range (ATR) calculation.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are less than or equal to 1.</exception>
    internal static void Validate(
        int lookbackPeriods)
    {
        if (lookbackPeriods <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackPeriods), lookbackPeriods,
                "Lookback periods must be greater than 1 for Average True Range.");
        }
    }
}
