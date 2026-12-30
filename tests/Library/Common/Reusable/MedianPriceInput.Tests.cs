namespace Reusables;

/// <summary>
/// Indicators defined on the median price read HL2 from each bar, whatever
/// the type of the list that holds it, and the reusable value of anything else.
/// </summary>
[TestClass]
public class MedianPriceInputTests : TestBase
{
    // bars in a list typed as IReusable, which is not an IReadOnlyList<IBar>
    private static readonly IReadOnlyList<IReusable> reusableBars
        = [.. Bars.Cast<IReusable>()];

    private static readonly IReadOnlyList<IReusable> medianValues
        = Bars.Use(CandlePart.HL2);

    // every other item is a bar
    private static readonly IReadOnlyList<IReusable> mixedItems
        = [.. Bars.Select(static (b, i) => i % 2 == 0
            ? (IReusable)b
            : new TimeValue(b.Timestamp, b.Value))];

    private static readonly IReadOnlyList<IReusable> mixedValues
        = [.. Bars.Select(static (b, i) => (IReusable)new TimeValue(
            b.Timestamp, i % 2 == 0 ? (double)(b.High + b.Low) / 2 : b.Value))];

    [TestMethod]
    public void Alligator_WithReusableBars_ReadsMedianPrice()
        => AssertStyles(
            static s => s.ToAlligator(),
            static s => s.ToAlligatorList(),
            static () => new AlligatorList(),
            static p => p.ToAlligatorHub());

    [TestMethod]
    public void Awesome_WithReusableBars_ReadsMedianPrice()
        => AssertStyles(
            static s => s.ToAwesome(),
            static s => s.ToAwesomeList(),
            static () => new AwesomeList(),
            static p => p.ToAwesomeHub());

    [TestMethod]
    public void FisherTransform_WithReusableBars_ReadsMedianPrice()
        => AssertStyles(
            static s => s.ToFisherTransform(),
            static s => s.ToFisherTransformList(),
            static () => new FisherTransformList(),
            static p => p.ToFisherTransformHub());

    [TestMethod]
    public void Gator_WithReusableBars_ReadsMedianPrice()
        => AssertStyles(
            static s => s.ToGator(),
            static s => s.ToGatorList(),
            static () => new GatorList(),
            static p => p.ToGatorHub());

    [TestMethod]
    public void HtTrendline_WithReusableBars_ReadsMedianPrice()
        => AssertStyles(
            static s => s.ToHtTrendline(),
            static s => s.ToHtTrendlineList(),
            static () => new HtTrendlineList(),
            static p => p.ToHtTrendlineHub());

    [TestMethod]
    public void Mama_WithReusableBars_ReadsMedianPrice()
        => AssertStyles(
            static s => s.ToMama(),
            static s => s.ToMamaList(),
            static () => new MamaList(),
            static p => p.ToMamaHub());

    private static void AssertStyles<TResult>(
        Func<IReadOnlyList<IReusable>, IReadOnlyList<TResult>> series,
        Func<IReadOnlyList<IReusable>, IReadOnlyList<TResult>> buffer,
        Func<BufferList<TResult>> emptyList,
        Func<IChainProvider<IReusable>, IStreamObservable<TResult>> hub)
        where TResult : ISeries
    {
        reusableBars.Should().NotBeAssignableTo<IReadOnlyList<IBar>>();

        IReadOnlyList<TResult> expected = series(medianValues);

        series(Bars).IsExactly(expected);
        series(reusableBars).IsExactly(expected);
        buffer(reusableBars).IsExactly(expected);
        AddEach(emptyList(), reusableBars).IsExactly(expected);

        BarHub barHub = new();
        IStreamObservable<TResult> observer = hub(barHub);
        barHub.Add(Bars);
        observer.Results.IsExactly(expected);
        barHub.EndTransmission();

        IReadOnlyList<TResult> expectedMixed = series(mixedValues);

        series(mixedItems).IsExactly(expectedMixed);
        buffer(mixedItems).IsExactly(expectedMixed);
        AddEach(emptyList(), mixedItems).IsExactly(expectedMixed);
    }

    private static BufferList<TResult> AddEach<TResult>(
        BufferList<TResult> list,
        IReadOnlyList<IReusable> items)
        where TResult : ISeries
    {
        IIncrementFromChain chain = (IIncrementFromChain)list;

        foreach (IReusable item in items)
        {
            chain.Add(item);
        }

        return list;
    }
}
