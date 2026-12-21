namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Gator Oscillator from incremental reusable values.
/// </summary>
public class GatorList : BufferList<GatorResult>, IIncrementFromChain
{
    private readonly AlligatorList _alligatorList = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="GatorList"/> class.
    /// </summary>
    public GatorList() { }

    /// <summary>
    /// Initializes a new instance of the <see cref="GatorList"/> class with initial reusable values.
    /// </summary>
    /// <param name="values">Initial reusable values to populate the list.</param>
    public GatorList(IReadOnlyList<IReusable> values)
        : this() => Add(values);

    /// <inheritdoc />
    public void Add(DateTime timestamp, double value)
    {
        _alligatorList.Add(timestamp, value);

        AddInternal(Count == 0
            ? new GatorResult(timestamp)
            : Gator.Increment(_alligatorList[^1], this[^1]));
    }

    /// <inheritdoc />
    public void Add(IReusable value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Add(value.Timestamp, value.Hl2OrValue());
    }

    /// <inheritdoc />
    public void Add(IReadOnlyList<IReusable> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        for (int i = 0; i < values.Count; i++)
        {
            Add(values[i].Timestamp, values[i].Hl2OrValue());
        }
    }

    /// <inheritdoc />
    public override void Clear()
    {
        base.Clear();
        _alligatorList.Clear();
    }

    /// <inheritdoc />
    protected override void PruneList()
    {
        // the alligator reads only its own buffers, so its list needs the newest row
        _alligatorList.MaxListSize = MaxListSize + 1;

        base.PruneList();
    }
}

public static partial class Gator
{
    /// <summary>
    /// Creates a buffer list for Gator Oscillator calculations.
    /// </summary>
    /// <param name="source">Collection of input values, time sorted.</param>
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static GatorList ToGatorList(
        this IReadOnlyList<IReusable> source)
        => new() { source };
}
