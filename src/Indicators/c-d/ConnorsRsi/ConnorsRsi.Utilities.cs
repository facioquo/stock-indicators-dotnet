using System.Numerics;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Provides utility methods for the Connors RSI indicator.
/// </summary>
public static partial class ConnorsRsi
{
    /// <summary>
    /// Calculates the percent of the prior gains in a window that are below the current one.
    /// </summary>
    /// <param name="gains">Prior gains, oldest first, ending with the current one.</param>
    /// <param name="rankPeriods">Quantity of prior gains in a full window.</param>
    /// <returns>Percent rank; null when any gain in the window is NaN.</returns>
    internal static double? PercentRank(ReadOnlySpan<double> gains, int rankPeriods)
    {
        double current = gains[^1];
        int width = Vector<double>.Count;
        int i = 0;

        Vector<double> currents = new(current);
        Vector<long> belowCounts = default;
        Vector<long> validCounts = default;

        // true lanes are -1, and only a NaN is unequal to itself
        for (; i <= gains.Length - width; i += width)
        {
            Vector<double> lane = new(gains[i..]);
            belowCounts -= Vector.LessThan(lane, currents);
            validCounts -= Vector.Equals(lane, lane);
        }

        long below = Vector.Sum(belowCounts);
        long valid = Vector.Sum(validCounts);

        for (; i < gains.Length; i++)
        {
            below += gains[i] < current ? 1 : 0;
            valid += double.IsNaN(gains[i]) ? 0 : 1;
        }

        return valid == gains.Length ? 100d * below / rankPeriods : null;
    }

    /// <summary>
    /// Validates the parameters for the Connors RSI calculation.
    /// </summary>
    /// <param name="rsiPeriods">Number of periods for the RSI calculation on the close price.</param>
    /// <param name="streakPeriods">Number of periods for the RSI calculation on the streak.</param>
    /// <param name="rankPeriods">Number of periods for the percent rank calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown when the RSI periods for the close price are less than or equal to 1,
    /// the RSI periods for the streak are less than or equal to 1,
    /// or the percent rank periods are less than or equal to 1.
    /// </exception>
    internal static void Validate(
        int rsiPeriods,
        int streakPeriods,
        int rankPeriods)
    {
        // check parameter arguments
        if (rsiPeriods <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(rsiPeriods), rsiPeriods,
                "RSI period for Close price must be greater than 1 for ConnorsRsi.");
        }

        if (streakPeriods <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(streakPeriods), streakPeriods,
                "RSI period for Streak must be greater than 1 for ConnorsRsi.");
        }

        if (rankPeriods <= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(rankPeriods), rankPeriods,
                "Percent Rank periods must be greater than 1 for ConnorsRsi.");
        }
    }
}
