using System.Collections;

namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Fixed-capacity window of the newest values, oldest first, that drops the oldest
/// value once full. It writes each value twice into a backing array of twice its
/// capacity, so the window is always one contiguous span and a per-period scan of it
/// costs no more than a loop over an array.
/// </summary>
/// <typeparam name="T">Value type.</typeparam>
internal sealed class RollingWindow<T> : IReadOnlyCollection<T>
{
    private readonly T[] _items; // two copies of each slot: [0, capacity) mirrored in [capacity, 2 * capacity)
    private readonly int _capacity;
    private int _head; // slot of the oldest value

    /// <summary>
    /// Initializes a new instance of the <see cref="RollingWindow{T}"/> class.
    /// </summary>
    /// <param name="capacity">Number of values the window holds once full.</param>
    internal RollingWindow(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
        _items = new T[2 * capacity];
    }

    /// <summary>
    /// Gets the number of values in the window.
    /// </summary>
    public int Count { get; private set; }

    /// <summary>
    /// Gets the values, oldest first.
    /// </summary>
    internal ReadOnlySpan<T> Span => new(_items, _head, Count);

    /// <summary>
    /// Adds the newest value, dropping the oldest once the window is full.
    /// </summary>
    /// <param name="value">Newest value.</param>
    internal void Add(T value)
    {
        int slot;

        if (Count == _capacity)
        {
            slot = _head;
            _head = _head + 1 == _capacity ? 0 : _head + 1;
        }
        else
        {
            slot = Count++; // the head stays at 0 until the window is full
        }

        _items[slot] = value;
        _items[slot + _capacity] = value;
    }

    /// <summary>
    /// Replaces the values with those of another window of the same capacity.
    /// </summary>
    /// <param name="source">Window to copy.</param>
    internal void CopyFrom(RollingWindow<T> source)
    {
        Array.Copy(source._items, _items, _items.Length);
        _head = source._head;
        Count = source.Count;
    }

    /// <summary>
    /// Removes every value.
    /// </summary>
    internal void Clear()
    {
        Array.Clear(_items);
        _head = 0;
        Count = 0;
    }

    /// <summary>
    /// Returns an enumerator over the values, oldest first.
    /// </summary>
    /// <returns>Span enumerator.</returns>
    public ReadOnlySpan<T>.Enumerator GetEnumerator() => Span.GetEnumerator();

    /// <inheritdoc/>
    IEnumerator<T> IEnumerable<T>.GetEnumerator()
    {
        for (int i = 0; i < Count; i++)
        {
            yield return _items[_head + i];
        }
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable<T>)this).GetEnumerator();
}
