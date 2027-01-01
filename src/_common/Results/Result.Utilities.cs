using System.Collections.ObjectModel;

namespace Skender.Stock.Indicators;

// RESULTS UTILITIES

public static partial class ResultUtility
{
    // CONDENSE (REMOVE null and NaN results)
    /// <include file='./info.xml' path='info/type[@name="CondenseT"]/*' />
    ///
    public static IEnumerable<TResult> Condense<TResult>(
        this IEnumerable<TResult> results)
        where TResult : IReusableResult
    {
        List<TResult> resultsList = results
            .ToList();

        resultsList
            .RemoveAll(match:
                static x => x.Value is null or (not null and double.NaN));

        return resultsList.ToSortedList();
    }

    // CONVERT TO TUPLE (default with pruning)
    /// <include file='./info.xml' path='info/type[@name="TupleChain"]/*' />
    ///
    public static Collection<(DateTime Date, double Value)> ToTupleChainable(
        this IEnumerable<IReusableResult> reusable)
        => reusable
            .ToTuple()
            .ToCollection();

    internal static List<(DateTime Date, double Value)> ToTuple(
        this IEnumerable<IReusableResult> reusable)
    {
        List<(DateTime date, double value)> prices = [];
        List<IReusableResult> reList = reusable.ToList();

        // position of the first period with a value, or -1 when none has one
        int firstIndex = reList.FindIndex(static x => x.Value is not null and not double.NaN);

        // skip leading periods without a value, unless that is all of them
        int startIndex = firstIndex == -1 ? 0 : firstIndex;

        for (int i = startIndex; i < reList.Count; i++)
        {
            IReusableResult r = reList[i];
            prices.Add(new(r.Date, r.Value.Null2NaN()));
        }

        return prices.OrderBy(static x => x.date).ToList();
    }

    // CONVERT TO TUPLE with non-nullable NaN value option and no pruning
    /// <include file='./info.xml' path='info/type[@name="TupleNaN"]/*' />
    ///
    public static Collection<(DateTime Date, double Value)> ToTupleNaN(
        this IEnumerable<IReusableResult> reusable)
    {
        List<IReusableResult> reList = reusable.ToSortedList();
        int length = reList.Count;

        Collection<(DateTime Date, double Value)> results = [];

        for (int i = 0; i < length; i++)
        {
            IReusableResult r = reList[i];
            results.Add(new(r.Date, r.Value.Null2NaN()));
        }

        return results;
    }
}
