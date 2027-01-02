namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Relative Strength Index (RSI).
/// </summary>
/// <remarks>
/// This implementation uses O(1) incremental updates per bar via Wilder's smoothing.
/// State restoration after rollback is properly handled in RollbackState() to maintain O(1) complexity
/// for normal streaming while allowing O(n) rebuild when needed.
/// </remarks>
public class RsiHub
    : ChainHub<IReusable, RsiResult>, IRsi
{
    private double _avgGain = double.NaN;
    private double _avgLoss = double.NaN;
    private double _rsi = double.NaN;

    // state after the provider items pruned so far; a rollback replays from it
    private double _boundaryGain = double.NaN;
    private double _boundaryLoss = double.NaN;
    private double _boundaryRsi = double.NaN;

    // recent state snapshots for O(1) near-tail rollback
    private readonly RollbackRing<(double AvgGain, double AvgLoss, double Rsi)> _rollback = new();

    internal RsiHub(
        IChainProvider<IReusable> provider,
        int lookbackPeriods) : base(provider)
    {
        Rsi.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;
        Name = $"RSI({lookbackPeriods})";

        // Validate cache size for warmup requirements
        ValidateCacheSize(lookbackPeriods * 2, Name);
        KeepPruneBoundary(lookbackPeriods);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; }

    /// <inheritdoc/>
    /// <remarks>
    /// O(1) complexity per bar using Wilder's smoothing for incremental updates.
    /// The initial SMA calculation at lookback period is O(k) where k = lookbackPeriods.
    /// </remarks>
    protected override (RsiResult result, int index)
        ToIndicator(IReusable item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);

        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        double currentValue = item.Value;

        // Get previous value for gain/loss calculation
        double prevValue = HasProviderAt(i - 1) ? ProviderAt(i - 1).Value : double.NaN;

        // Calculate current gain/loss - O(1)
        double gain;
        double loss;
        if (!double.IsNaN(currentValue) && !double.IsNaN(prevValue))
        {
            gain = currentValue > prevValue ? currentValue - prevValue : 0;
            loss = currentValue < prevValue ? prevValue - currentValue : 0;
        }
        else
        {
            gain = loss = double.NaN;
        }

        // Re/initialize average gain/loss when needed - O(k)
        // This happens at first calculable position OR when state is NaN
        if (i + ProviderPrunedCount >= LookbackPeriods && (double.IsNaN(_avgGain) || double.IsNaN(_avgLoss)))
        {
            (double sumGain, double sumLoss) = CalculateInitialSums(i);

            _avgGain = sumGain / LookbackPeriods;
            _avgLoss = sumLoss / LookbackPeriods;

            _rsi = Rsi.Score(_avgGain, _avgLoss);
        }
        // Incremental update using Wilder's smoothing - O(1)
        else if (i + ProviderPrunedCount > LookbackPeriods)
        {
            // NaN input leaves the averages NaN, and the next period re-initializes
            _rsi = Rsi.Increment(LookbackPeriods, gain, loss, ref _avgGain, ref _avgLoss, _rsi);
        }

        // snapshot state for O(1) near-tail rollback
        _rollback.Add(item.Timestamp, (_avgGain, _avgLoss, _rsi));

        // candidate result
        RsiResult r = new(
            Timestamp: item.Timestamp,
            Rsi: _rsi.NaN2Null());

        return (r, i);
    }

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"RSI({LookbackPeriods})");

    /// <inheritdoc/>
    private protected override byte BoundaryStateVersion => 2;

    // the state at the prune boundary, which the rebuild after a restore replays from
    /// <inheritdoc/>
    private protected override void WriteBoundaryState(BinaryWriter writer)
    {
        writer.Write(_boundaryGain);
        writer.Write(_boundaryLoss);
        writer.Write(_boundaryRsi);
    }

    /// <inheritdoc/>
    private protected override Action ReadBoundaryState(BinaryReader reader)
    {
        double boundaryGain = reader.ReadDouble();
        double boundaryLoss = reader.ReadDouble();
        double boundaryRsi = reader.ReadDouble();

        return () => {
            _boundaryGain = boundaryGain;
            _boundaryLoss = boundaryLoss;
            _boundaryRsi = boundaryRsi;
        };
    }

    /// <summary>
    /// Restores the RSI state up to the specified timestamp.
    /// Called during Add/Remove operations and explicit Rebuild() calls.
    /// </summary>
    /// <remarks>
    /// This method rebuilds the state from the prune boundary, or from the first
    /// calculable position, up to the position just before the rollback timestamp.
    /// This ensures that when ToIndicator is subsequently called during replay,
    /// the state is correct for incremental updates.
    /// </remarks>
    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _avgGain = _boundaryGain;
        _avgLoss = _boundaryLoss;
        _rsi = _boundaryRsi;

        // Not enough data to initialize state
        if (restoreIndex < 0 || restoreIndex + ProviderPrunedCount < LookbackPeriods)
        {
            return;
        }

        // O(1) fast path: restore the exact state snapshot recorded when the
        // restore-point item was processed (near-tail rollbacks, the common
        // case for live corrections and forming-bar updates)
        if (_rollback.TryGet(
            ProviderCache[restoreIndex].Timestamp,
            out (double AvgGain, double AvgLoss, double Rsi) snapshot))
        {
            _avgGain = snapshot.AvgGain;
            _avgLoss = snapshot.AvgLoss;
            _rsi = snapshot.Rsi;
            return;
        }

        for (int p = FirstCalculable(); p <= restoreIndex; p++)
        {
            Replay(p, ref _avgGain, ref _avgLoss, ref _rsi);
        }
    }

    /// <inheritdoc/>
    private protected override void AdvanceBoundary(int providerCount)
    {
        for (int p = FirstCalculable(); p < providerCount; p++)
        {
            Replay(p, ref _boundaryGain, ref _boundaryLoss, ref _boundaryRsi);
        }
    }

    // first cache index past the warmup
    private int FirstCalculable()
        => (int)Math.Max(0, LookbackPeriods - ProviderPrunedCount);

    // replays the same step as ToIndicator: re/initialize while state is NaN,
    // then apply Wilder's smoothing
    private void Replay(int p, ref double avgGain, ref double avgLoss, ref double rsi)
    {
        if (double.IsNaN(avgGain) || double.IsNaN(avgLoss))
        {
            (double sumGain, double sumLoss) = CalculateInitialSums(p);
            avgGain = sumGain / LookbackPeriods;
            avgLoss = sumLoss / LookbackPeriods;
            rsi = Rsi.Score(avgGain, avgLoss);
            return;
        }

        double pPrevVal = ProviderAt(p - 1).Value;
        double pCurrVal = ProviderAt(p).Value;

        if (!double.IsNaN(pCurrVal) && !double.IsNaN(pPrevVal))
        {
            double pGain = pCurrVal > pPrevVal ? pCurrVal - pPrevVal : 0;
            double pLoss = pCurrVal < pPrevVal ? pPrevVal - pCurrVal : 0;

            rsi = Rsi.Increment(LookbackPeriods, pGain, pLoss, ref avgGain, ref avgLoss, rsi);
        }
        else
        {
            // NaN contaminates state, re-initialized at a later position
            avgGain = double.NaN;
            avgLoss = double.NaN;
            rsi = double.NaN;
        }
    }

    // Calculates the initial sum of gains and losses over the lookback period.
    private (double sumGain, double sumLoss) CalculateInitialSums(int endIndex)
    {
        double sumGain = 0;
        double sumLoss = 0;

        for (int p = endIndex - LookbackPeriods + 1; p <= endIndex; p++)
        {
            double pPrevVal = ProviderAt(p - 1).Value;
            double pCurrVal = ProviderAt(p).Value;

            if (!double.IsNaN(pCurrVal) && !double.IsNaN(pPrevVal))
            {
                sumGain += pCurrVal > pPrevVal ? pCurrVal - pPrevVal : 0;
                sumLoss += pCurrVal < pPrevVal ? pPrevVal - pCurrVal : 0;
            }
            else
            {
                // NaN contaminates the sum - exit early
                return (double.NaN, double.NaN);
            }
        }

        return (sumGain, sumLoss);
    }
}

public static partial class Rsi
{
    /// <summary>
    /// Creates an RSI streaming hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <returns>An RSI hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the chain provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the lookback periods are invalid.</exception>
    public static RsiHub ToRsiHub(
        this IChainProvider<IReusable> chainProvider,
        int lookbackPeriods = 14)
        => new(chainProvider, lookbackPeriods);
}
