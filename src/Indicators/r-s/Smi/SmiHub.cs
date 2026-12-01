namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Represents a Stochastic Momentum Index (SMI) stream hub that calculates SMI with signal line.
/// </summary>
public sealed class SmiHub
    : ChainHub<IBar, SmiResult>, ISmi
{
    private readonly SmiState _state;

    internal SmiHub(
        IStreamObservable<IBar> provider,
        int lookbackPeriods = 13,
        int firstSmoothPeriods = 25,
        int secondSmoothPeriods = 2,
        int signalPeriods = 9) : base(provider)
    {
        Smi.Validate(lookbackPeriods, firstSmoothPeriods, secondSmoothPeriods, signalPeriods);

        LookbackPeriods = lookbackPeriods;
        FirstSmoothPeriods = firstSmoothPeriods;
        SecondSmoothPeriods = secondSmoothPeriods;
        SignalPeriods = signalPeriods;

        K1 = 2d / (firstSmoothPeriods + 1);
        K2 = 2d / (secondSmoothPeriods + 1);
        KS = 2d / (signalPeriods + 1);

        Name = $"SMI({lookbackPeriods},{firstSmoothPeriods},{secondSmoothPeriods},{signalPeriods})";

        _state = new SmiState(lookbackPeriods, K1, K2, KS);

        ValidateCacheSize(lookbackPeriods, Name);

        Reinitialize();
    }

    /// <inheritdoc/>
    public int LookbackPeriods { get; init; }

    /// <inheritdoc/>
    public int FirstSmoothPeriods { get; init; }

    /// <inheritdoc/>
    public int SecondSmoothPeriods { get; init; }

    /// <inheritdoc/>
    public int SignalPeriods { get; init; }

    /// <inheritdoc/>
    public double K1 { get; private init; }

    /// <inheritdoc/>
    public double K2 { get; private init; }

    /// <inheritdoc/>
    public double KS { get; private init; }

    /// <inheritdoc/>
    protected override (SmiResult result, int index)
        ToIndicator(IBar item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        (double smi, double signal) = _state.Increment(
            (double)item.High, (double)item.Low, (double)item.Close);

        SmiResult result = new(
            Timestamp: item.Timestamp,
            Smi: smi.NaN2Null(),
            Signal: signal.NaN2Null());

        return (result, i);
    }

    /// <inheritdoc/>
    protected override void RollbackState(int restoreIndex)
    {
        _state.Reset();

        for (int p = 0; p <= restoreIndex; p++)
        {
            IBar bar = ProviderCache[p];
            _ = _state.Increment((double)bar.High, (double)bar.Low, (double)bar.Close);
        }
    }
}

public static partial class Smi
{
    /// <summary>
    /// Creates a Stochastic Momentum Index (SMI) streaming hub from a bars provider.
    /// </summary>
    /// <param name="barProvider">Bar provider.</param>
    /// <param name="lookbackPeriods">Number of periods for the lookback window.</param>
    /// <param name="firstSmoothPeriods">Number of periods for the first smoothing.</param>
    /// <param name="secondSmoothPeriods">Number of periods for the second smoothing.</param>
    /// <param name="signalPeriods">Number of periods for the signal line smoothing.</param>
    /// <returns>A Stochastic Momentum Index hub.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the bar provider is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when parameters are invalid.</exception>
    public static SmiHub ToSmiHub(
        this IStreamObservable<IBar> barProvider,
        int lookbackPeriods = 13,
        int firstSmoothPeriods = 25,
        int secondSmoothPeriods = 2,
        int signalPeriods = 9)
        => new(barProvider, lookbackPeriods, firstSmoothPeriods, secondSmoothPeriods, signalPeriods);
}
