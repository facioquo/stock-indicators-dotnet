namespace Performance;

internal static class HubExtensions
{
    /// <summary>
    /// Returns the hub's results after unsubscribing it, so a benchmark that attaches to a
    /// shared provider leaves no observer behind to slow the next operation.
    /// </summary>
    internal static IReadOnlyList<TOut> DetachedResults<TIn, TOut>(this StreamHub<TIn, TOut> hub)
        where TIn : ISeries
        where TOut : ISeries
    {
        IReadOnlyList<TOut> results = hub.Results;
        hub.Unsubscribe();
        return results;
    }
}
