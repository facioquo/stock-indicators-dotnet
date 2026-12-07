namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Fixed-size ring of the newest items a hub has pruned, so a rollback to the
/// head of the cache can still read the history just before it.
/// </summary>
/// <typeparam name="T">Pruned item type.</typeparam>
internal sealed class BoundaryRing<T>
{
    private readonly T[] _items;
    private int _next;  // next write position

    /// <summary>
    /// Initializes a new instance of the <see cref="BoundaryRing{T}"/> class.
    /// </summary>
    /// <param name="capacity">Maximum retained items.</param>
    internal BoundaryRing(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _items = new T[capacity];
    }

    /// <summary>
    /// Gets the maximum number of retained items.
    /// </summary>
    internal int Capacity => _items.Length;

    /// <summary>
    /// Gets the number of retained items.
    /// </summary>
    internal int Count { get; private set; }

    /// <summary>
    /// Adds the next pruned item, dropping the oldest once full.
    /// </summary>
    /// <param name="item">Pruned item, in timeline order.</param>
    internal void Add(T item)
    {
        _items[_next] = item;
        _next = (_next + 1) % _items.Length;

        if (Count < _items.Length)
        {
            Count++;
        }
    }

    /// <summary>
    /// Gets a retained item counted back from the newest, where 1 is the newest.
    /// </summary>
    /// <param name="back">Position from the newest, from 1 to <see cref="Count"/>.</param>
    /// <returns>The retained item.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The ring does not hold that item.</exception>
    internal T FromEnd(int back)
    {
        if (back < 1 || back > Count)
        {
            throw new ArgumentOutOfRangeException(nameof(back), back,
                $"The boundary holds {Count} pruned items.");
        }

        return _items[(_next - back + _items.Length) % _items.Length];
    }

    /// <summary>
    /// Copies the retained items, oldest first.
    /// </summary>
    /// <returns>The retained items.</returns>
    internal T[] ToArray()
    {
        T[] items = new T[Count];

        for (int i = 0; i < items.Length; i++)
        {
            items[i] = FromEnd(Count - i);
        }

        return items;
    }
}
