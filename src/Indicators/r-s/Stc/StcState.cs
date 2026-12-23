namespace FacioQuo.Stock.Indicators;

/// <summary>
/// Incremental Schaff Trend Cycle state shared by the series, buffer list, and stream hub:
/// the MACD values of the cycle window and the newest raw %K values.
/// </summary>
internal sealed class StcState
{
    private CircularDoubleBuffer _macds;  // mutable struct: never readonly

    internal StcState(int cyclePeriods)
        => _macds = new CircularDoubleBuffer(cyclePeriods);

    /// <summary>
    /// Gets the newest three raw %K values, oldest first; each is NaN while incalculable.
    /// </summary>
    internal (double Older, double Prior, double Newest) RawK { get; private set; } = NoRawK;

    /// <summary>
    /// Gets the raw %K values from before the first period.
    /// </summary>
    internal static (double Older, double Prior, double Newest) NoRawK
        => (double.NaN, double.NaN, double.NaN);

    /// <summary>
    /// Advances the state by one period.
    /// </summary>
    /// <param name="macd">MACD of the period, or NaN.</param>
    /// <returns>STC, NaN while incalculable.</returns>
    internal double Increment(double macd)
    {
        AddMacd(macd);

        double rawK = _macds.IsFull
            ? Stc.RawK(macd, _macds.GetMax(), _macds.GetMin(), RawK.Newest)
            : double.NaN;

        RawK = (RawK.Prior, RawK.Newest, rawK);

        return (RawK.Older + RawK.Prior + RawK.Newest) / 3;
    }

    /// <summary>
    /// Takes in a MACD value without scoring it, for refilling the cycle window.
    /// </summary>
    /// <param name="macd">MACD of the period, or NaN, which restarts the window.</param>
    internal void AddMacd(double macd)
    {
        if (double.IsNaN(macd))
        {
            _macds.Clear();
        }
        else
        {
            _macds.Add(macd);
        }
    }

    /// <summary>
    /// Empties the cycle window and sets the raw %K values.
    /// </summary>
    /// <param name="rawK">Newest three raw %K values, oldest first.</param>
    internal void Reset((double Older, double Prior, double Newest) rawK)
    {
        _macds.Clear();
        RawK = rawK;
    }
}
