namespace FacioQuo.Stock.Indicators;

// the snapshot generator writes the rest of the snapshot code for this list
[ListSnapshot]
public partial class VwmaList
{
    /// <inheritdoc/>
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"VWMA({LookbackPeriods})");
}
