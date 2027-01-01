namespace Skender.Stock.Indicators;

// SCHAFF TREND CYCLE (SERIES)
public static partial class Indicator
{
    internal static List<StcResult> CalcStc(
        this List<(DateTime, double)> tpList,
        int cyclePeriods,
        int fastPeriods,
        int slowPeriods)
    {
        // check parameter arguments
        ValidateStc(cyclePeriods, fastPeriods, slowPeriods);

        // initialize results
        int length = tpList.Count;
        List<StcResult> results = new(length);
        List<MacdResult> macd = tpList.CalcMacd(fastPeriods, slowPeriods, 1);
        double?[] rawK = new double?[length];

        // roll through MACD, to get its smoothed stochastic
        for (int i = 0; i < length; i++)
        {
            StcResult r = new(macd[i].Date);
            results.Add(r);

            if (i + 1 < slowPeriods + cyclePeriods - 1)
            {
                continue;
            }

            rawK[i] = CalcStcRawK(macd, i, cyclePeriods, i > 0 ? rawK[i - 1] : null);

            if (i >= 2)
            {
                r.Stc = (rawK[i - 2] + rawK[i - 1] + rawK[i]) / 3;
            }
        }

        return results;
    }

    // stochastic of MACD, which keeps its prior value when there is no range
    private static double? CalcStcRawK(
        List<MacdResult> macd, int i, int cyclePeriods, double? priorK)
    {
        double high = double.MinValue;
        double low = double.MaxValue;

        for (int p = i + 1 - cyclePeriods; p <= i; p++)
        {
            if (macd[p].Macd is not double m)
            {
                return null;
            }

            high = Math.Max(high, m);
            low = Math.Min(low, m);
        }

        double value = macd[i].Macd.Null2NaN();

        return high == low ? priorK ?? 0
            : value >= high ? 100
            : value <= low ? 0
            : 100 * (value - low) / (high - low);
    }

    // parameter validation
    private static void ValidateStc(
        int cyclePeriods,
        int fastPeriods,
        int slowPeriods)
    {
        // check parameter arguments
        if (cyclePeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(cyclePeriods), cyclePeriods,
                "Trend Cycle periods must be greater than 0 for STC.");
        }

        if (fastPeriods <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fastPeriods), fastPeriods,
                "Fast periods must be greater than 0 for STC.");
        }

        if (slowPeriods <= fastPeriods)
        {
            throw new ArgumentOutOfRangeException(nameof(slowPeriods), slowPeriods,
                "Slow periods must be greater than the fast period for STC.");
        }
    }
}
