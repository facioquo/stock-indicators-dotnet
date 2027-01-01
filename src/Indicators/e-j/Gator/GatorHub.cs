namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Streaming hub for Gator Oscillator.
/// </summary>
public class GatorHub
   : StreamHub<AlligatorResult, GatorResult>
{
    internal GatorHub(IChainProvider<IReusable> chainProvider)
        : this(chainProvider.ToAlligatorHub())
        => OwnProvider();

    internal GatorHub(AlligatorHub alligatorHub)
        : base(alligatorHub)
    {
        ArgumentNullException.ThrowIfNull(alligatorHub);
        Name = "GATOR()";
        KeepPruneBoundary(1);
        Reinitialize();
    }

    /// <inheritdoc/>
    protected override (GatorResult result, int index)
        ToIndicator(AlligatorResult item, int? indexHint)
    {
        ArgumentNullException.ThrowIfNull(item);
        int i = indexHint ?? ProviderCache.IndexOf(item, true);

        GatorResult r = HasResultAt(i - 1)
            ? Gator.Increment(item, ResultAt(i - 1))
            : new GatorResult(item.Timestamp);

        return (r, i);
    }

    /// <inheritdoc/>
    private protected override byte BoundaryStateVersion => 2;

    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => "GATOR";
}

public static partial class Gator
{
    /// <summary>
    /// Creates a Gator hub from a chain provider.
    /// </summary>
    /// <param name="chainProvider">Chain provider.</param>
    /// <returns>A Gator hub.</returns>
    /// <exception cref="OverflowException">Thrown when a bar's High and Low prices sum outside the <see cref="decimal"/> range.</exception>
    public static GatorHub ToGatorHub(
        this IChainProvider<IReusable> chainProvider)
        => new(chainProvider);

    /// <summary>
    /// Creates a new Gator hub, using values from an existing Alligator hub.
    /// </summary>
    /// <param name="alligatorHub">Alligator hub.</param>
    /// <returns>A Gator hub.</returns>
    /// <remarks>
    /// <para>IMPORTANT: This is not a normal chaining approach.</para>
    /// This extension overrides and enables a chain that specifically
    /// reuses the existing <see cref="AlligatorHub"/> in its internal construction.
    ///</remarks>
    public static GatorHub ToGatorHub(
        this AlligatorHub alligatorHub)
        => new(alligatorHub);
}
