namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Endpoint Moving Average (EPMA) from incremental reusable values.
/// </summary>
/// <remarks>
/// <para>
/// <b>Memory Management:</b> This implementation maintains a cache of all added values
/// to support the EPMA calculation which requires global position indices. The cache
/// is automatically pruned when it exceeds <see cref="MaxCacheSize"/> items, keeping
/// only the minimum required for the lookback period plus a buffer, and is trimmed
/// with the list when <see cref="BufferList{TResult}.MaxListSize"/> pruning occurs.
/// </para>
/// </remarks>
public class EpmaList : BufferList<EpmaResult>, IIncrementFromChain, IEpma
{
    private const int MaxCacheSize = 1000;

    private readonly List<IReusable> _cache = [];

    // values pruned from the cache, to keep X values at their absolute positions
    private int _cacheOffset;

    /// <summary>
    /// Initializes a new instance of the <see cref="EpmaList"/> class.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public EpmaList(int lookbackPeriods)
    {
        Epma.Validate(lookbackPeriods);
        LookbackPeriods = lookbackPeriods;

        Name = $"EPMA({lookbackPeriods})";
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="EpmaList"/> class with initial reusable values.
    /// </summary>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    /// <param name="values">Initial reusable values to populate the list.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="lookbackPeriods"/> is invalid.</exception>
    public EpmaList(int lookbackPeriods, IReadOnlyList<IReusable> values)
        : this(lookbackPeriods) => Add(values);

    /// <inheritdoc />
    public int LookbackPeriods { get; init; }

    /// <summary>
    /// Gets the quantity of values held in the internal cache.
    /// </summary>
    internal int CacheCount => _cache.Count;

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        _cache.Add(new TimeValue(Timestamp: timestamp, Value: value));

        double epma = Epma.Increment(_cache, LookbackPeriods, _cache.Count - 1, _cacheOffset);

        AddInternal(new EpmaResult(timestamp, epma.NaN2Null()));

        if (_cache.Count > MaxCacheSize)
        {
            TrimCache(LookbackPeriods);
        }
    }

    /// <inheritdoc />
    public void Add(IReusable value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Add(value.Timestamp, value.Value);
    }

    /// <inheritdoc />
    public void Add(IReadOnlyList<IReusable> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        for (int i = 0; i < values.Count; i++)
        {
            Add(values[i].Timestamp, values[i].Value);
        }
    }

    /// <inheritdoc />
    public override void Clear()
    {
        _cache.Clear();
        _cacheOffset = 0;
        base.Clear();
    }

    /// <summary>
    /// Synchronizes pruning of the internal cache with the parent list.
    /// </summary>
    protected override void PruneList()
    {
        base.PruneList();

        // Keep no more cache history than the list retains,
        // but at least LookbackPeriods elements for calculations
        TrimCache(Math.Max(LookbackPeriods, Count));
    }

    /// <summary>
    /// Removes the oldest cache elements, retaining the most recent <paramref name="keepCount"/>.
    /// </summary>
    /// <param name="keepCount">Quantity of most recent cache elements to retain.</param>
    private void TrimCache(int keepCount)
    {
        int removeCount = _cache.Count - keepCount;

        if (removeCount > 0)
        {
            _cache.RemoveRange(0, removeCount);
            _cacheOffset += removeCount;
        }
    }
}

public static partial class Epma
{
    /// <summary>
    /// Creates a buffer list for Endpoint Moving Average (EPMA) calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <param name="lookbackPeriods">Quantity of periods in lookback window.</param>
    public static EpmaList ToEpmaList(
        this IReadOnlyList<IReusable> source,
        int lookbackPeriods = 10)
        => new(lookbackPeriods) { source };
}
