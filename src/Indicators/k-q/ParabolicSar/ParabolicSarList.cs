namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Parabolic SAR (Stop and Reverse) from incremental bars.
/// </summary>
public class ParabolicSarList : BufferList<ParabolicSarResult>, IIncrementFromBar, IParabolicSar
{
    private readonly ParabolicSarState _state;

    /// <summary>
    /// Initializes a new instance of the <see cref="ParabolicSarList"/> class.
    /// </summary>
    /// <param name="accelerationStep">Acceleration step for the SAR calculation. Default is 0.02.</param>
    /// <param name="maxAccelerationFactor">Maximum acceleration factor for the SAR calculation. Default is 0.2.</param>
    public ParabolicSarList(
        double accelerationStep = 0.02,
        double maxAccelerationFactor = 0.2)
        : this(accelerationStep, maxAccelerationFactor, accelerationStep)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ParabolicSarList"/> class.
    /// </summary>
    /// <param name="accelerationStep">Acceleration step for the SAR calculation.</param>
    /// <param name="maxAccelerationFactor">Maximum acceleration factor for the SAR calculation.</param>
    /// <param name="initialFactor">Initial acceleration factor for the SAR calculation.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="initialFactor"/> is invalid.</exception>
    public ParabolicSarList(
        double accelerationStep,
        double maxAccelerationFactor,
        double initialFactor)
    {
        ParabolicSar.Validate(accelerationStep, maxAccelerationFactor, initialFactor);
        AccelerationStep = accelerationStep;
        MaxAccelerationFactor = maxAccelerationFactor;
        InitialFactor = initialFactor;

        _state = new ParabolicSarState(accelerationStep, maxAccelerationFactor, initialFactor);

        Name = $"PARABOLICSAR({accelerationStep}, {maxAccelerationFactor})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ParabolicSarList"/> class with initial bars.
    /// </summary>
    /// <param name="accelerationStep">Acceleration step for the SAR calculation.</param>
    /// <param name="maxAccelerationFactor">Maximum acceleration factor for the SAR calculation.</param>
    /// <param name="initialFactor">Initial acceleration factor for the SAR calculation.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public ParabolicSarList(
        double accelerationStep,
        double maxAccelerationFactor,
        double initialFactor,
        IReadOnlyList<IBar> bars)
        : this(accelerationStep, maxAccelerationFactor, initialFactor) => Add(bars);

    /// <inheritdoc />
    public double AccelerationStep { get; init; }

    /// <inheritdoc />
    public double MaxAccelerationFactor { get; init; }

    /// <inheritdoc />
    public double InitialFactor { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        (double sar, bool? isReversal) = _state.Increment((double)bar.High, (double)bar.Low);
        AddInternal(new ParabolicSarResult(bar.Timestamp, sar.NaN2Null(), isReversal));
    }

    /// <inheritdoc />
    public void Add(IReadOnlyList<IBar> bars)
    {
        ArgumentNullException.ThrowIfNull(bars);

        for (int i = 0; i < bars.Count; i++)
        {
            Add(bars[i]);
        }
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _state.Reset();
    }
}

/// <summary>
/// Parabolic SAR interface.
/// </summary>
public interface IParabolicSar
{
    /// <inheritdoc />
    double AccelerationStep { get; }

    /// <inheritdoc />
    double MaxAccelerationFactor { get; }

    /// <inheritdoc />
    double InitialFactor { get; }
}

public static partial class ParabolicSar
{
    /// <summary>
    /// Creates a buffer list for Parabolic SAR calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="accelerationStep">Acceleration step increment</param>
    /// <param name="maxAccelerationFactor">Maximum acceleration factor</param>
    public static ParabolicSarList ToParabolicSarList(
        this IReadOnlyList<IBar> bars,
        double accelerationStep = 0.02,
        double maxAccelerationFactor = 0.2)
        => new(accelerationStep, maxAccelerationFactor) { bars };

    /// <summary>
    /// Creates a buffer list for Parabolic SAR calculations with custom initial factor.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="accelerationStep">Acceleration step increment</param>
    /// <param name="maxAccelerationFactor">Maximum acceleration factor</param>
    /// <param name="initialFactor">Initial acceleration factor</param>
    public static ParabolicSarList ToParabolicSarList(
        this IReadOnlyList<IBar> bars,
        double accelerationStep,
        double maxAccelerationFactor,
        double initialFactor)
        => new(accelerationStep, maxAccelerationFactor, initialFactor) { bars };
}
