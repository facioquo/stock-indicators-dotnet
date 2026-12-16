using System.Globalization;
using System.Reflection;

// the buffer list snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0002

namespace BufferLists;

/// <summary>
/// Compiles a list with every type the snapshot generator writes, through the real generator, and
/// requires a restore to bring back each field and result member exactly.
/// </summary>
[TestClass]
public class BufferListSnapshotProbe : TestBase
{
    [TestMethod]
    public void Restore_EverySupportedType_ComesBackExactly()
    {
        ProbeList source = new(4);
        for (int i = 0; i < 9; i++)
        {
            source.Add(i);
        }

        byte[] snapshot = source.CaptureSnapshot();

        ProbeList restored = new(4);
        restored.RestoreSnapshot(snapshot);

        restored.Describe().Should().Be(source.Describe());
        restored.Should().Equal(source);
        restored[5].Real.Should().Be(double.NaN);
        restored.CaptureSnapshot().Should().Equal(snapshot);

        source.Add(9);
        restored.Add(9);
        restored.Describe().Should().Be(source.Describe());
    }

    [TestMethod]
    public void Restore_AnotherConfiguration_IsRejectedByItsValues()
    {
        // the identity names only the lookback, but the configuration block also holds the factor
        ProbeList source = new(4);
        source.Add(1);
        ProbeList other = new(4, factor: 3);

        Action restore = () => other.RestoreSnapshot(source.CaptureSnapshot());

        restore.Should().ThrowExactly<InvalidDataException>().WithMessage("*configured differently*");
    }

    [TestMethod]
    public void EveryListWithAnIdentity_IsGeneratedAndTested()
    {
        // a list that overrides SnapshotIdentity without [ListSnapshot] would report no support silently
        Type[] lists = [.. typeof(BufferList<>).Assembly.GetTypes()
            .Where(static t => t.IsClass && !t.IsAbstract && IsBufferList(t))];

        Type[] withIdentity = [.. lists.Where(static t =>
            t.GetProperty("SnapshotIdentity", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly) is not null)];

        withIdentity.Should().NotBeEmpty();
        withIdentity.Should().OnlyContain(static t => t.GetCustomAttribute<ListSnapshotAttribute>() != null);
        lists.Where(static t => t.GetCustomAttribute<ListSnapshotAttribute>() != null).Should().BeEquivalentTo(withIdentity);

        // each one runs the shared cases
        Type[] tested = [.. typeof(BufferListSnapshotProbe).Assembly.GetTypes()
            .Select(static t => t.BaseType)
            .Where(static b => b is { IsGenericType: true } && b.GetGenericTypeDefinition() == typeof(BufferListStateSnapshotCases<,>))
            .Select(static b => b.GetGenericArguments()[0])];

        tested.Should().BeEquivalentTo(withIdentity);

        static bool IsBufferList(Type type)
        {
            for (Type t = type.BaseType; t is not null; t = t.BaseType)
            {
                if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(BufferList<>))
                {
                    return true;
                }
            }

            return false;
        }
    }
}

/// <summary>
/// A result with a member of every type the snapshot generator writes.
/// </summary>
internal sealed record ProbeResult(
    DateTime Timestamp,
    double Real,
    double? MaybeReal,
    int Whole,
    int? MaybeWhole,
    long Big,
    long? MaybeBig,
    decimal Money,
    decimal? MaybeMoney,
    bool Flag,
    bool? MaybeFlag,
    DateTime? MaybeTime) : ISeries;

/// <summary>
/// A list with state of every type the snapshot generator writes: scalars, their nullable forms,
/// a tuple window, a settable auto-property, and read-only configuration.
/// </summary>
internal sealed partial class ProbeList : BufferList<ProbeResult>
{
    [SnapshotWindow(nameof(Lookback))]
    private readonly Queue<(double Real, int Whole, bool Flag, decimal Money, long Big, DateTime Time)> _window = new();

    private readonly double _factor;
    private int _whole;
    private long _big;
    private decimal _money;
    private DateTime _time;
    private bool _flag;
    private double? _maybeReal;
    private int? _maybeWhole;
    private long? _maybeBig;
    private decimal? _maybeMoney;
    private DateTime? _maybeTime;
    private bool? _maybeFlag;

    internal ProbeList(int lookback, double factor = 2)
    {
        Lookback = lookback;
        _factor = factor;
        Name = string.Create(CultureInfo.InvariantCulture, $"PROBE({lookback})");
    }

    internal int Lookback { get; }

    internal double Total { get; private set; }

    internal void Add(int step)
    {
        DateTime t = new(2020, 1, 1, 0, 0, 0, step % 2 == 0 ? DateTimeKind.Utc : DateTimeKind.Local);
        t = t.AddDays(step);

        if (_window.Count == Lookback)
        {
            _window.Dequeue();
        }

        _window.Enqueue((step * 0.5, step, step % 3 == 0, step * 1.25m, step * 1_000_000_000L, t));
        _whole += step;
        _big += step * 3L;
        _money += 0.1m;
        _time = t;
        _flag = !_flag;
        _maybeReal = step % 2 == 0 ? step * _factor : null;
        _maybeWhole = step % 3 == 0 ? null : step;
        _maybeBig = step % 4 == 0 ? null : -step;
        _maybeMoney = step % 2 == 1 ? step / 3m : null;
        _maybeTime = step % 2 == 0 ? t : null;
        _maybeFlag = step % 3 == 0 ? null : step % 2 == 0;
        Total += step * _factor;

        // a NaN result value, as an infinite input can give, must come back as written
        AddInternal(new ProbeResult(
            t, step == 5 ? double.NaN : Total, _maybeReal, _whole, _maybeWhole, _big, _maybeBig, _money, _maybeMoney, _flag, _maybeFlag, _maybeTime));
    }

    internal string Describe() => string.Join(
        "|",
        string.Join(",", _window),
        _whole, _big, _money, _time.Ticks, _time.Kind, _flag,
        _maybeReal, _maybeWhole, _maybeBig, _maybeMoney, _maybeTime?.Ticks, _maybeFlag, Total);
}

// the opt-in, in a part of its own as the library's lists keep it
[ListSnapshot]
internal sealed partial class ProbeList
{
    private protected override string SnapshotIdentity
        => string.Create(CultureInfo.InvariantCulture, $"PROBE({Lookback})");
}
