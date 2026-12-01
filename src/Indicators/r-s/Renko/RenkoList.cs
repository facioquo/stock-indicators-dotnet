namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Renko Chart from incremental bar values.
/// </summary>
public class RenkoList : BufferList<RenkoResult>, IIncrementFromBar, IRenko
{
    private readonly RenkoState _state;
    private readonly List<RenkoResult> _bricks = [];

    /// <inheritdoc/>
    /// <remarks>
    /// One bar can complete several bricks, which share its timestamp.
    /// Strict ordering compares brick timestamps, so out-of-order input that completes no brick is not detected.
    /// </remarks>
    private protected override bool AllowsRepeatedTimestamps => true;

    /// <summary>
    /// Initializes a new instance of the <see cref="RenkoList"/> class.
    /// </summary>
    /// <param name="brickSize">Size of each Renko brick.</param>
    /// <param name="endType">Price candle end type to use as the brick threshold.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="endType"/> is invalid.</exception>
    public RenkoList(
        decimal brickSize,
        EndType endType = EndType.Close
    )
    {
        Renko.Validate(brickSize);
        BrickSize = brickSize;
        EndType = endType;

        _state = new RenkoState(brickSize, endType);

        Name = FormattableString.Invariant($"RENKO({brickSize}, {endType})");
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RenkoList"/> class with initial bars.
    /// </summary>
    /// <param name="brickSize">Size of each Renko brick.</param>
    /// <param name="endType">Price candle end type to use as the brick threshold.</param>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    public RenkoList(
        decimal brickSize,
        EndType endType,
        IReadOnlyList<IBar> bars
    )
        : this(brickSize, endType) => Add(bars);

    /// <inheritdoc/>
    public decimal BrickSize { get; init; }

    /// <inheritdoc/>
    public EndType EndType { get; init; }

    /// <inheritdoc />
    public void Add(IBar bar)
    {
        ArgumentNullException.ThrowIfNull(bar);

        _state.Increment(bar, _bricks);

        for (int b = 0; b < _bricks.Count; b++)
        {
            AddInternal(_bricks[b]);
        }

        _bricks.Clear();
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

public static partial class Renko
{
    /// <summary>
    /// Creates a buffer list for Renko Chart calculations.
    /// </summary>
    /// <param name="bars">Aggregate OHLCV price bars, time sorted.</param>
    /// <param name="brickSize">Size of each Renko brick.</param>
    /// <param name="endType">Price candle end type to use as the brick threshold.</param>
    /// <returns>A buffer list for Renko Chart calculations.</returns>
    public static RenkoList ToRenkoList(
        this IReadOnlyList<IBar> bars,
        decimal brickSize,
        EndType endType = EndType.Close)
        => new(brickSize, endType) { bars };
}
