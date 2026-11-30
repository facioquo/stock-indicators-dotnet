namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Connors RSI indicator in a streaming context.
/// </summary>
public class ConnorsRsiHub
    : ChainHub<IReusable, ConnorsRsiResult>, IConnorsRsi
{
    private readonly IReadOnlyList<IReusable> _barCache;  // Original bar provider's cache
    private readonly List<double> streakBuffer;
    private readonly Queue<double> gainBuffer;
    private double streak;
    private double prevValue;
    private double streakAvgGain;
    private double streakAvgLoss;

    // RSI of streak shows from this many periods past its lookback, as in the static series
    private const int RsiWarmupOffset = 2;

    internal ConnorsRsiHub(
        IChainProvider<IReusable> provider,
        int rsiPeriods,
        int streakPeriods,
        int rankPeriods)
        : base(provider.ToRsiHub(rsiPeriods))
    {
        ArgumentNullException.ThrowIfNull(provider);
        ConnorsRsi.Validate(rsiPeriods, streakPeriods, rankPeriods);

        _barCache = provider.Results;  // Keep reference to original bars
        RsiPeriods = rsiPeriods;
        StreakPeriods = streakPeriods;
        RankPeriods = rankPeriods;

        Name = $"CRSI({RsiPeriods},{streakPeriods},{rankPeriods})";

        // Initialize state
        streakBuffer = [];
        gainBuffer = new Queue<double>(rankPeriods + 1);
        streak = 0;
        prevValue = double.NaN;
        streakAvgGain = double.NaN;
        streakAvgLoss = double.NaN;

        // Validate cache size for warmup requirements
        int requiredWarmup = (rsiPeriods * 2) + Math.Max(streakPeriods, rankPeriods);
        ValidateCacheSize(requiredWarmup, Name);

        OwnProvider();
        Reinitialize();
    }

    /// <inheritdoc/>
    public int RsiPeriods { get; init; }

    /// <inheritdoc/>
    public int StreakPeriods { get; init; }

    /// <inheritdoc/>
    public int RankPeriods { get; init; }
    /// <inheritdoc/>
    protected override (ConnorsRsiResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        // Get RSI from the item (RsiResult)
        double? rsi = (item as RsiResult)?.Rsi;

        // Get original bar value from the cached bar provider results
        double currentValue = _barCache[i].Value;
        double currentStreak;

        if (i == 0)
        {
            prevValue = currentValue;
            currentStreak = 0;
            streakBuffer.Add(currentStreak);
        }
        else
        {
            // Calculate streak of up or down
            if (double.IsNaN(currentValue) || double.IsNaN(prevValue))
            {
                streak = double.NaN;
            }
            else if (currentValue > prevValue)
            {
                if (streak >= 0)
                {
                    streak++;
                }
                else
                {
                    streak = 1;
                }
            }
            else if (currentValue < prevValue)
            {
                if (streak <= 0)
                {
                    streak--;
                }
                else
                {
                    streak = -1;
                }
            }
            else
            {
                streak = 0;
            }

            currentStreak = streak;
            streakBuffer.Add(currentStreak);
        }

        // RSI of streak, as the static series runs RSI over the streak values
        double? rsiStreak = UpdateStreakRsi(i, currentStreak);

        // Calculate gain for percent rank
        double gain = double.IsNaN(currentValue) || double.IsNaN(prevValue) || prevValue <= 0
            ? double.NaN
            : (currentValue - prevValue) / prevValue;

        gainBuffer.Enqueue(gain);
        if (gainBuffer.Count > RankPeriods + 1)
        {
            gainBuffer.Dequeue();
        }

        // Calculate percent rank
        double? percentRank = null;
        if (i >= RankPeriods && !double.IsNaN(gain))
        {
            int qty = 0;
            bool isViableRank = true;

            foreach (double g in gainBuffer)
            {
                if (double.IsNaN(g))
                {
                    isViableRank = false;
                    break;
                }

                if (g < gain)
                {
                    qty++;
                }
            }

            percentRank = isViableRank ? 100.0 * qty / RankPeriods : null;
        }

        // Calculate ConnorsRsi
        double? connorsRsi = null;
        int startPeriod = Math.Max(RsiPeriods, Math.Max(StreakPeriods, RankPeriods)) + RsiWarmupOffset;

        if (i >= startPeriod - 1 && rsi.HasValue && rsiStreak.HasValue && percentRank.HasValue)
        {
            connorsRsi = (rsi.Value + rsiStreak.Value + percentRank.Value) / 3;
        }

        // Update previous value
        prevValue = currentValue;

        // Candidate result
        ConnorsRsiResult r = new(
            Timestamp: item.Timestamp,
            Streak: currentStreak,
            Rsi: rsi,
            RsiStreak: rsiStreak,
            PercentRank: percentRank,
            ConnorsRsi: connorsRsi);

        return (r, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        // Reset state
        streak = 0;
        prevValue = double.NaN;
        streakAvgGain = double.NaN;
        streakAvgLoss = double.NaN;
        gainBuffer.Clear();
        streakBuffer.Clear();

        if (restoreIndex < 0)
        {
            return;
        }

        // Replay values to restore state
        for (int i = 0; i <= restoreIndex; i++)
        {
            // Get original bar value from the cached bar provider results
            double value = _barCache[i].Value;

            // Restore streak
            if (i == 0)
            {
                prevValue = value;
                streak = 0;
                streakBuffer.Add(0);
                // Match ToIndicator: at i=0, prevValue is set to currentValue before
                // the gain formula, so gain = (value - value)/value = 0.
                gainBuffer.Enqueue(!double.IsNaN(value) && value > 0 ? 0.0 : double.NaN);
            }
            else
            {
                // Calculate streak
                if (double.IsNaN(value) || double.IsNaN(prevValue))
                {
                    streak = double.NaN;
                }
                else if (value > prevValue)
                {
                    if (streak >= 0)
                    {
                        streak++;
                    }
                    else
                    {
                        streak = 1;
                    }
                }
                else if (value < prevValue)
                {
                    if (streak <= 0)
                    {
                        streak--;
                    }
                    else
                    {
                        streak = -1;
                    }
                }
                else
                {
                    streak = 0;
                }

                streakBuffer.Add(streak);

                _ = UpdateStreakRsi(i, streak);

                // Restore gain buffer
                double gain = double.IsNaN(value) || double.IsNaN(prevValue) || prevValue <= 0
                    ? double.NaN
                    : (value - prevValue) / prevValue;

                gainBuffer.Enqueue(gain);
                if (gainBuffer.Count > RankPeriods + 1)
                {
                    gainBuffer.Dequeue();
                }

                prevValue = value;
            }
        }
    }

    /// <summary>
    /// Advances the streak RSI averages (Wilder's smoothing) by one period.
    /// A NaN streak leaves the averages NaN, and they re-initialize as an
    /// SMA once the lookback window is clear, as RSI does.
    /// </summary>
    /// <param name="i">Index of the period.</param>
    /// <param name="currentStreak">Streak value at <paramref name="i"/>.</param>
    /// <returns>The streak RSI, or null while incalculable or in warmup.</returns>
    private double? UpdateStreakRsi(int i, double currentStreak)
    {
        if (i == 0)
        {
            return null;
        }

        double prevStreak = streakBuffer[i - 1];
        double gain = double.NaN;
        double loss = double.NaN;

        if (!double.IsNaN(currentStreak) && !double.IsNaN(prevStreak))
        {
            gain = currentStreak > prevStreak ? currentStreak - prevStreak : 0;
            loss = currentStreak < prevStreak ? prevStreak - currentStreak : 0;
        }

        double rsi = double.NaN;

        // re/initialize as SMA of the window's gains and losses
        if (i >= StreakPeriods && (double.IsNaN(streakAvgGain) || double.IsNaN(streakAvgLoss)))
        {
            double sumGain = 0;
            double sumLoss = 0;

            for (int p = i - StreakPeriods + 1; p <= i; p++)
            {
                double s1 = streakBuffer[p - 1];
                double s2 = streakBuffer[p];

                if (double.IsNaN(s1) || double.IsNaN(s2))
                {
                    sumGain = sumLoss = double.NaN;
                    break;
                }

                sumGain += s2 > s1 ? s2 - s1 : 0;
                sumLoss += s2 < s1 ? s1 - s2 : 0;
            }

            streakAvgGain = sumGain / StreakPeriods;
            streakAvgLoss = sumLoss / StreakPeriods;

            if (!double.IsNaN(streakAvgGain / streakAvgLoss))
            {
                rsi = Rsi(streakAvgGain, streakAvgLoss);
            }
        }

        // Wilder's smoothing
        else if (i > StreakPeriods)
        {
            streakAvgGain = ((streakAvgGain * (StreakPeriods - 1)) + gain) / StreakPeriods;
            streakAvgLoss = ((streakAvgLoss * (StreakPeriods - 1)) + loss) / StreakPeriods;

            if (!double.IsNaN(streakAvgLoss))
            {
                rsi = Rsi(streakAvgGain, streakAvgLoss);
            }
        }

        // populate only after the static series warmup
        return i >= StreakPeriods + RsiWarmupOffset ? rsi.NaN2Null() : null;

        static double Rsi(double avgGain, double avgLoss)
            => avgLoss > 0 ? 100 - (100 / (1 + (avgGain / avgLoss))) : 100;
    }

    /// <inheritdoc/>
    protected override void PruneState(DateTime toTimestamp)
    {
        // Keep streakBuffer aligned with Cache by ensuring same count.
        // Use Cache.Count directly rather than relying on timestamps since
        // streakBuffer doesn't store timestamps.
        int targetSize = Cache.Count;
        if (streakBuffer.Count > targetSize)
        {
            int excessCount = streakBuffer.Count - targetSize;
            streakBuffer.RemoveRange(0, excessCount);
        }

        // gainBuffer is a sliding window, it doesn't need explicit pruning
        // as it naturally maintains only the most recent RankPeriods+1 items
    }
}

public static partial class ConnorsRsi
{
    /// <summary>
    /// Creates a ConnorsRsi streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="rsiPeriods">Number of periods to use for the RSI calculation. Default is 3.</param>
    /// <param name="streakPeriods">Number of periods to use for the streak calculation. Default is 2.</param>
    /// <param name="rankPeriods">Number of periods to use for the percent rank calculation. Default is 100.</param>
    /// <returns>A ConnorsRsi hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when any of the parameters are invalid.</exception>
    public static ConnorsRsiHub ToConnorsRsiHub(
        this IChainProvider<IReusable> chainProvider,
        int rsiPeriods = 3,
        int streakPeriods = 2,
        int rankPeriods = 100)
    {
        // validate before the inner hub subscribes, so a bad argument cannot strand it
        ConnorsRsi.Validate(rsiPeriods, streakPeriods, rankPeriods);
        return new(chainProvider, rsiPeriods, streakPeriods, rankPeriods);
    }
}
