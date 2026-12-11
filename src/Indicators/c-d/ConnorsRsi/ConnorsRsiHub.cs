namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Connors RSI indicator in a streaming context.
/// </summary>
public class ConnorsRsiHub
    : ChainHub<IReusable, ConnorsRsiResult>, IConnorsRsi
{
    private readonly IReadOnlyList<IReusable> _barCache;  // Original bar provider's cache
    private readonly StreakState _state;

    // state after the provider items pruned so far; a rollback replays from it
    private readonly StreakState _boundary;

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

        _state = new StreakState(streakPeriods, rankPeriods);
        _boundary = new StreakState(streakPeriods, rankPeriods);

        // Validate cache size for warmup requirements
        int requiredWarmup = (rsiPeriods * 2) + Math.Max(streakPeriods, rankPeriods);
        ValidateCacheSize(requiredWarmup, Name);

        OwnProvider();
        Reinitialize();
    }

    /// <inheritdoc/>
    public int RsiPeriods { get; }

    /// <inheritdoc/>
    public int StreakPeriods { get; }

    /// <inheritdoc/>
    public int RankPeriods { get; }

    /// <inheritdoc/>
    protected override (ConnorsRsiResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        int i = indexHint ?? ProviderCache.IndexOf(item, true);
        long n = i + ProviderPrunedCount;

        // Get RSI from the item (RsiResult)
        double? rsi = (item as RsiResult)?.Rsi;

        // Get original bar value from the cached bar provider results
        (double currentStreak, double rsiValue, double gain) = _state.Increment(_barCache[i].Value, n);

        // populate only after the static series warmup
        double? rsiStreak = n >= StreakPeriods + RsiWarmupOffset ? rsiValue.NaN2Null() : null;

        // Calculate percent rank
        double? percentRank = null;
        if (n >= RankPeriods && !double.IsNaN(gain))
        {
            int qty = 0;
            bool isViableRank = true;

            foreach (double g in _state.Gains)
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

        if (n >= startPeriod - 1 && rsi.HasValue && rsiStreak.HasValue && percentRank.HasValue)
        {
            connorsRsi = (rsi.Value + rsiStreak.Value + percentRank.Value) / 3;
        }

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
        _state.CopyFrom(_boundary);

        // Replay values to restore state
        for (int i = 0; i <= restoreIndex; i++)
        {
            _ = _state.Increment(_barCache[i].Value, i + ProviderPrunedCount);
        }
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int i = 0; i < providerCount; i++)
        {
            _ = _boundary.Increment(_barCache[i].Value, i + ProviderPrunedCount);
        }
    }

    /// <summary>
    /// Streak, its RSI, and the gain window, advanced one period at a time.
    /// </summary>
    private sealed class StreakState
    {
        private readonly int _streakPeriods;
        private readonly int _rankPeriods;

        // newest streaks, enough for the RSI of streak seed window
        private readonly Queue<double> _streaks;

        private double _streak;
        private double _prevValue = double.NaN;
        private double _avgGain = double.NaN;
        private double _avgLoss = double.NaN;

        internal StreakState(int streakPeriods, int rankPeriods)
        {
            _streakPeriods = streakPeriods;
            _rankPeriods = rankPeriods;
            _streaks = new Queue<double>(streakPeriods + 1);
            Gains = new Queue<double>(rankPeriods + 1);
        }

        /// <summary>
        /// Gets the gains of the newest periods, for the percent rank.
        /// </summary>
        internal Queue<double> Gains { get; }

        /// <summary>
        /// Advances the state by one period.
        /// </summary>
        /// <param name="value">Bar value of the period.</param>
        /// <param name="n">Position of the period in the timeline.</param>
        /// <returns>The streak, its RSI (NaN when not calculable), and the gain.</returns>
        internal (double Streak, double RsiStreak, double Gain) Increment(double value, long n)
        {
            if (n == 0)
            {
                _prevValue = value;
                _streak = 0;
            }

            // Calculate streak of up or down
            else if (double.IsNaN(value) || double.IsNaN(_prevValue))
            {
                _streak = double.NaN;
            }
            else if (value > _prevValue)
            {
                _streak = _streak >= 0 ? _streak + 1 : 1;
            }
            else if (value < _prevValue)
            {
                _streak = _streak <= 0 ? _streak - 1 : -1;
            }
            else
            {
                _streak = 0;
            }

            _streaks.Update(_streakPeriods + 1, _streak);

            double rsi = n == 0 ? double.NaN : StreakRsi(n);

            // Calculate gain for percent rank
            double gain = double.IsNaN(value) || double.IsNaN(_prevValue) || _prevValue <= 0
                ? double.NaN
                : (value - _prevValue) / _prevValue;

            Gains.Update(_rankPeriods + 1, gain);

            _prevValue = value;
            return (_streak, rsi, gain);
        }

        /// <summary>
        /// Sets this state to a copy of <paramref name="other"/>, which has the same periods.
        /// </summary>
        /// <param name="other">State to copy.</param>
        internal void CopyFrom(StreakState other)
        {
            _streaks.CopyFrom(other._streaks);
            Gains.CopyFrom(other.Gains);
            _streak = other._streak;
            _prevValue = other._prevValue;
            _avgGain = other._avgGain;
            _avgLoss = other._avgLoss;
        }

        /// <summary>
        /// Writes this state for a snapshot record.
        /// </summary>
        /// <param name="writer">Record writer.</param>
        internal void Write(BinaryWriter writer)
        {
            writer.Write(_streak);
            writer.Write(_prevValue);
            writer.Write(_avgGain);
            writer.Write(_avgLoss);
            SnapshotCodec.WriteWindow(writer, _streaks);
            SnapshotCodec.WriteWindow(writer, Gains);
        }

        /// <summary>
        /// Reads a state written by <see cref="Write"/>, changing nothing.
        /// </summary>
        /// <param name="reader">Record reader.</param>
        /// <returns>Sets this state to the one read.</returns>
        /// <exception cref="InvalidDataException">A window holds more values than this state keeps.</exception>
        internal Action Read(BinaryReader reader)
        {
            double streak = reader.ReadDouble();
            double prevValue = reader.ReadDouble();
            double avgGain = reader.ReadDouble();
            double avgLoss = reader.ReadDouble();
            double[] streaks = SnapshotCodec.ReadWindow(reader, _streakPeriods + 1);
            double[] gains = SnapshotCodec.ReadWindow(reader, _rankPeriods + 1);

            return () => {
                _streak = streak;
                _prevValue = prevValue;
                _avgGain = avgGain;
                _avgLoss = avgLoss;
                SnapshotCodec.LoadWindow(_streaks, streaks);
                SnapshotCodec.LoadWindow(Gains, gains);
            };
        }

        private double StreakRsi(long n)
        {
            double prevStreak = StreakBack(1);
            double gain = double.NaN;
            double loss = double.NaN;

            if (!double.IsNaN(_streak) && !double.IsNaN(prevStreak))
            {
                gain = _streak > prevStreak ? _streak - prevStreak : 0;
                loss = _streak < prevStreak ? prevStreak - _streak : 0;
            }

            // re/initialize as SMA of the window's gains and losses
            if (n >= _streakPeriods && (double.IsNaN(_avgGain) || double.IsNaN(_avgLoss)))
            {
                double sumGain = 0;
                double sumLoss = 0;

                for (int back = _streakPeriods - 1; back >= 0; back--)
                {
                    double s1 = StreakBack(back + 1);
                    double s2 = StreakBack(back);

                    if (double.IsNaN(s1) || double.IsNaN(s2))
                    {
                        sumGain = sumLoss = double.NaN;
                        break;
                    }

                    sumGain += s2 > s1 ? s2 - s1 : 0;
                    sumLoss += s2 < s1 ? s1 - s2 : 0;
                }

                _avgGain = sumGain / _streakPeriods;
                _avgLoss = sumLoss / _streakPeriods;

                return double.IsNaN(_avgGain / _avgLoss) ? double.NaN : Rsi(_avgGain, _avgLoss);
            }

            // Wilder's smoothing
            if (n > _streakPeriods)
            {
                _avgGain = ((_avgGain * (_streakPeriods - 1)) + gain) / _streakPeriods;
                _avgLoss = ((_avgLoss * (_streakPeriods - 1)) + loss) / _streakPeriods;

                return double.IsNaN(_avgLoss) ? double.NaN : Rsi(_avgGain, _avgLoss);
            }

            return double.NaN;

            static double Rsi(double avgGain, double avgLoss)
                => avgLoss > 0 ? 100 - (100 / (1 + (avgGain / avgLoss))) : 100;
        }

        // streak counted back from the newest, where 0 is the newest
        private double StreakBack(int back) => _streaks.ElementAt(_streaks.Count - 1 - back);
    }

    // the streak state at the prune boundary, which the rebuild after a restore replays from
    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
        => _boundary.Write(writer);

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
        => _boundary.Read(reader);

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"CRSI({RsiPeriods},{StreakPeriods},{RankPeriods})");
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
        Validate(rsiPeriods, streakPeriods, rankPeriods);
        return new(chainProvider, rsiPeriods, streakPeriods, rankPeriods);
    }
}
