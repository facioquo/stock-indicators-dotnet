namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Marks a <c>partial</c> buffer list whose snapshot code the source generator writes:
/// its state from every field that can change after construction, and its results by column.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
internal sealed class ListSnapshotAttribute : Attribute;

/// <summary>
/// Bounds a window field of a snapshot list: a restore rejects a window with more items than the
/// member named here holds.
/// </summary>
/// <param name="capacity">Name of the list member that holds the window's capacity.</param>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property, Inherited = false)]
internal sealed class SnapshotWindowAttribute(string capacity) : Attribute
{
    /// <summary>
    /// Gets the name of the list member that holds the window's capacity.
    /// </summary>
    public string Capacity { get; } = capacity;
}
