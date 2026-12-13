namespace FacioQuo.Stock.Indicators;

public static partial class BarParts
{
    /// <summary>
    /// validate the CandlePart selection
    /// </summary>
    /// <param name="candlePart">The <see cref="CandlePart" /> element.</param>
    /// <returns>The validated <paramref name="candlePart"/> value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a parameter is out of the valid range</exception>
    internal static CandlePart Validate(CandlePart candlePart)
        => Enum.IsDefined(candlePart)
            ? candlePart
            : throw new ArgumentOutOfRangeException(
                nameof(candlePart), candlePart, "Invalid candlePart provided.");

    /// <summary>
    /// convert TBar element to a basic <see cref="TimeValue"/> class
    /// </summary>
    /// <param name="q">Bar to convert</param>
    /// <param name="candlePart">The <see cref="CandlePart" /> element.</param>
    /// <returns>Date and value pair</returns>
    internal static TimeValue ToBarPart(this IBar q, CandlePart candlePart)
        => new(q.Timestamp, q.ToBarPartValue(candlePart));

    /// <summary>
    /// convert IBar to value based on CandlePart
    /// </summary>
    /// <param name="q">Bar to convert</param>
    /// <param name="candlePart">The <see cref="CandlePart" /> element.</param>
    /// <returns>Value of bar part</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a parameter is out of the valid range</exception>
    internal static double ToBarPartValue(this IBar q, CandlePart candlePart)

        => candlePart switch {

            CandlePart.Open => (double)q.Open,
            CandlePart.High => (double)q.High,
            CandlePart.Low => (double)q.Low,
            CandlePart.Close => (double)q.Close,
            CandlePart.Volume => (double)q.Volume,
            CandlePart.HL2 => AveragePrice(q.High, q.Low),
            CandlePart.HLC3 => AveragePrice(q.High, q.Low, q.Close),
            CandlePart.OC2 => AveragePrice(q.Open, q.Close),
            CandlePart.OHL3 => AveragePrice(q.Open, q.High, q.Low),
            CandlePart.OHLC4 => AveragePrice(q.Open, q.High, q.Low, q.Close),

            _ => throw new ArgumentOutOfRangeException(
                nameof(candlePart), candlePart, "Invalid candlePart provided.")
        };

    // A nonzero scale limits the magnitude to decimal.MaxValue / 10.
    // Four prices of at most 1e28 each also fit in a decimal sum.
    private static bool IsLarge(decimal price)
        => price.Scale == 0 && decimal.Abs(price) > 1e28m;

    private static double AveragePrice(decimal a, decimal b)
        => IsLarge(a) || IsLarge(b)
            ? AverageLargePrices(a, b)
            : (double)(a + b) / 2;

    private static double AveragePrice(decimal a, decimal b, decimal c)
        => IsLarge(a) || IsLarge(b) || IsLarge(c)
            ? AverageLargePrices(a, b, c)
            : (double)(a + b + c) / 3;

    private static double AveragePrice(decimal a, decimal b, decimal c, decimal d)
        => IsLarge(a) || IsLarge(b) || IsLarge(c) || IsLarge(d)
            ? AverageLargePrices(a, b, c, d)
            : (double)(a + b + c + d) / 4;

    private static double AverageLargePrices(params ReadOnlySpan<decimal> prices)
    {
        // Four 96-bit integer parts fit in Int128. Add them before converting
        // to double so that opposite signs can cancel without losing low bits.
        Int128 whole = 0;
        decimal fraction = 0;
        foreach (decimal price in prices)
        {
            whole += (Int128)price;
            fraction += price % 1;
        }

        // Recombine before rounding when there is room for all four fractions.
        if (Int128.Abs(whole) <= (Int128)decimal.MaxValue - prices.Length)
        {
            return (double)((decimal)whole + fraction) / prices.Length;
        }

        // At this magnitude every midpoint between doubles is an integer.
        // Keep the side of the midpoint by encoding a nonzero fractional
        // remainder as a signed half unit before the cast.
        whole += (Int128)fraction;
        Int128 twiceSum = (2 * whole) + decimal.Sign(fraction % 1);
        return (double)twiceSum / (2 * prices.Length);
    }

    /// <summary>
    /// conditional HL2 value if IBar type
    /// </summary>
    /// <typeparam name="T">Type of record</typeparam>
    /// <param name="item">Item to process</param>
    /// <returns>HL2 value if bar type or reusable value</returns>
    internal static double Hl2OrValue<T>(
        this T item)
        where T : IReusable
        => item.BarPartOrValue(CandlePart.HL2);

    /// <summary>
    /// conditional CandlePart value if IBar type
    /// </summary>
    /// <typeparam name="T">Type of record</typeparam>
    /// <param name="item">Item to process</param>
    /// <param name="candlePart">The <see cref="CandlePart" /> element.</param>
    /// <returns>Converted reusable value</returns>
    internal static double BarPartOrValue<T>(
        this T item, CandlePart candlePart)
        where T : IReusable
        => item is IBar q
            ? q.ToBarPartValue(candlePart)
            : item.Value;

    /// <summary>
    /// Uses CandlePart to sort and convert a list from an
    /// <see cref="IBar"/> to and <see cref="IReusable"/> type.
    /// </summary>
    /// <remarks>
    /// Use this conversion if your source list needs to
    /// conditionally use something other than Close price
    /// as the IReusable value.
    ///<para>
    /// If you provide a list of
    /// IReusable items that are not IBar, it will simply
    /// cast itself from <typeparamref name="T"/>.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">Type of record</typeparam>
    /// <param name="items">List of IBar or IReusable items</param>
    /// <param name="candlePart">The <see cref="CandlePart" /> element.</param>
    /// <returns>List of IReusable items</returns>
    internal static IReadOnlyList<IReusable> ToPreferredList<T>(
        this IReadOnlyList<T> items, CandlePart candlePart)
        where T : IReusable
    {
        ArgumentNullException.ThrowIfNull(items);

        return items is IReadOnlyList<IBar> bars

            ? bars.ToBarPart(candlePart)

            : items is IReadOnlyList<IReusable> reusable // fast-path: already the right type
                ? reusable

                : items
                    .Cast<IReusable>()
                    .ToList();
    }
}
