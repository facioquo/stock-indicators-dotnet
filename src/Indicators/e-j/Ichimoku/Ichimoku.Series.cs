namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Ichimoku Cloud indicator.
/// </summary>
public static partial class Ichimoku
{
    /// <summary>
    /// Converts a list of bars to Ichimoku Cloud results using default parameters.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line).</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line).</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B). Default is 52.</param>
    /// <returns>A list of Ichimoku Cloud results.</returns>
    public static IReadOnlyList<IchimokuResult> ToIchimoku(
        this IReadOnlyList<IBar> bars,
        int tenkanPeriods = 9,
        int kijunPeriods = 26,
        int senkouBPeriods = 52)
        => bars
            .ToSortedList()
            .ToIchimoku(
                tenkanPeriods,
                kijunPeriods,
                senkouBPeriods,
                kijunPeriods,
                kijunPeriods);

    /// <summary>
    /// Converts a list of bars to Ichimoku Cloud results with specified parameters.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line).</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line).</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B).</param>
    /// <param name="offsetPeriods">Number of periods for the offset.</param>
    /// <returns>A list of Ichimoku Cloud results.</returns>
    public static IReadOnlyList<IchimokuResult> ToIchimoku(
        this IReadOnlyList<IBar> bars,
        int tenkanPeriods,
        int kijunPeriods,
        int senkouBPeriods,
        int offsetPeriods)
        => bars
            .ToSortedList()
            .ToIchimoku(
                tenkanPeriods,
                kijunPeriods,
                senkouBPeriods,
                offsetPeriods,
                offsetPeriods);

    /// <summary>
    /// Calculates the Ichimoku Cloud indicator.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line).</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line).</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B).</param>
    /// <param name="senkouOffset">Number of periods for the Senkou offset.</param>
    /// <param name="chikouOffset">Number of periods for the Chikou offset.</param>
    /// <returns>A list of Ichimoku Cloud results.</returns>
    public static IReadOnlyList<IchimokuResult> ToIchimoku(
        this IReadOnlyList<IBar> bars,
        int tenkanPeriods,
        int kijunPeriods,
        int senkouBPeriods,
        int senkouOffset,
        int chikouOffset)
    {
        // check parameter arguments
        ArgumentNullException.ThrowIfNull(bars);
        Validate(
            tenkanPeriods,
            kijunPeriods,
            senkouBPeriods,
            senkouOffset,
            chikouOffset);

        // initialize
        int length = bars.Count;
        List<IchimokuResult> results = [with(length)];

        int senkouStartPeriod = Math.Max(
            2 * senkouOffset,
            Math.Max(tenkanPeriods, kijunPeriods)) - 1;

        // roll through source values
        for (int i = 0; i < length; i++)
        {
            IBar q = bars[i];

            double? tenkanSen = i >= tenkanPeriods - 1
                ? Midpoint(bars, i, tenkanPeriods)
                : null;

            double? kijunSen = i >= kijunPeriods - 1
                ? Midpoint(bars, i, kijunPeriods)
                : null;

            // senkou span A
            double? senkouSpanA = null;

            if (i >= senkouStartPeriod)
            {
                if (senkouOffset == 0)
                {
                    senkouSpanA = (tenkanSen + kijunSen) / 2;
                }
                else
                {
                    IchimokuResult skq = results[i - senkouOffset];
                    senkouSpanA = (skq.TenkanSen + skq.KijunSen) / 2;
                }
            }

            double? senkouSpanB = i >= senkouOffset + senkouBPeriods - 1
                ? Midpoint(bars, i - senkouOffset, senkouBPeriods)
                : null;

            // chikou line
            double? chikouSpan = null;

            if (i + chikouOffset < bars.Count)
            {
                chikouSpan = (double)bars[i + chikouOffset].Close;
            }

            results.Add(new(
                Timestamp: q.Timestamp,
                TenkanSen: tenkanSen,
                KijunSen: kijunSen,
                SenkouSpanA: senkouSpanA,
                SenkouSpanB: senkouSpanB,
                ChikouSpan: chikouSpan));
        }

        return results;
    }

    /// <summary>
    /// Calculates the forward (leading) Senkou span values that project past the last bar, using default parameters.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="barInterval">Time between bars, used to extrapolate forward timestamps.</param>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line).</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line), also the Senkou offset.</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B).</param>
    /// <returns>
    /// One result per forward period after the last bar, holding only Senkou Span A and B values.
    /// </returns>
    public static IReadOnlyList<IchimokuResult> ToIchimokuForward(
        this IReadOnlyList<IBar> bars,
        TimeSpan barInterval,
        int tenkanPeriods = 9,
        int kijunPeriods = 26,
        int senkouBPeriods = 52)
        => bars.ToIchimokuForward(
            barInterval,
            tenkanPeriods,
            kijunPeriods,
            senkouBPeriods,
            kijunPeriods);

    /// <summary>
    /// Calculates the forward (leading) Senkou span values that project past the last bar.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="barInterval">Time between bars, used to extrapolate forward timestamps.</param>
    /// <param name="tenkanPeriods">Number of periods for the Tenkan-sen (conversion line).</param>
    /// <param name="kijunPeriods">Number of periods for the Kijun-sen (base line).</param>
    /// <param name="senkouBPeriods">Number of periods for the Senkou Span B (leading span B).</param>
    /// <param name="senkouOffset">Number of periods for the Senkou offset, and the number of forward periods returned.</param>
    /// <returns>
    /// One result per forward period after the last bar, holding only Senkou Span A and B values.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when <paramref name="barInterval"/> is not positive or any period parameter is out of range.
    /// </exception>
    public static IReadOnlyList<IchimokuResult> ToIchimokuForward(
        this IReadOnlyList<IBar> bars,
        TimeSpan barInterval,
        int tenkanPeriods,
        int kijunPeriods,
        int senkouBPeriods,
        int senkouOffset)
    {
        // check parameter arguments
        ArgumentNullException.ThrowIfNull(bars);
        Validate(
            tenkanPeriods,
            kijunPeriods,
            senkouBPeriods,
            senkouOffset,
            senkouOffset);

        if (barInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(barInterval), barInterval,
                "Bar interval must be greater than zero for Ichimoku Cloud forward periods.");
        }

        // initialize
        IReadOnlyList<IBar> sorted = bars.ToSortedList();
        int length = sorted.Count;

        if (length == 0)
        {
            return [];
        }

        List<IchimokuResult> results = [with(senkouOffset)];

        int senkouStartPeriod = Math.Max(
            2 * senkouOffset,
            Math.Max(tenkanPeriods, kijunPeriods)) - 1;

        DateTime lastTimestamp = sorted[length - 1].Timestamp;

        // project each forward period from the bar it is offset from
        for (int j = 1; j <= senkouOffset; j++)
        {
            int i = length - 1 + j;  // forward position
            int s = i - senkouOffset; // source bar position

            double? senkouSpanA = null;
            double? senkouSpanB = null;

            if (s >= 0)
            {
                if (i >= senkouStartPeriod
                 && s >= tenkanPeriods - 1
                 && s >= kijunPeriods - 1)
                {
                    senkouSpanA = (Midpoint(sorted, s, tenkanPeriods)
                                 + Midpoint(sorted, s, kijunPeriods)) / 2;
                }

                if (s >= senkouBPeriods - 1)
                {
                    senkouSpanB = Midpoint(sorted, s, senkouBPeriods);
                }
            }

            results.Add(new(
                Timestamp: lastTimestamp + (barInterval * j),
                TenkanSen: null,
                KijunSen: null,
                SenkouSpanA: senkouSpanA,
                SenkouSpanB: senkouSpanB,
                ChikouSpan: null));
        }

        return results;
    }

    /// <summary>
    /// Midpoint of the highest high and lowest low over the <paramref name="periods"/> bars ending at <paramref name="last"/>.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="last">Index of the last bar in the window.</param>
    /// <param name="periods">Number of bars in the window.</param>
    /// <returns>The midpoint.</returns>
    private static double Midpoint(
        IReadOnlyList<IBar> bars, int last, int periods)
    {
        double max = double.MinValue;
        double min = double.MaxValue;

        for (int p = last - periods + 1; p <= last; p++)
        {
            IBar d = bars[p];

            if ((double)d.High > max)
            {
                max = (double)d.High;
            }

            if ((double)d.Low < min)
            {
                min = (double)d.Low;
            }
        }

        return (min + max) / 2d;
    }
}
