using System.Collections;
using System.Reflection;

// the stream hub snapshot members are experimental; this file exercises them on purpose
#pragma warning disable FQSI0001

namespace Observables;

/// <summary>
/// The byte layout of boundary state that <c>StateSnapshotCases.BoundaryMembers</c> can't describe:
/// kept steps, a tuple, and execution IDs. Swapping two fields in both the writer and the reader still
/// restores exactly, but misreads the snapshots saved before it.
/// </summary>
[TestClass]
public class StateSnapshotLayout : TestBase
{
    private const int CacheSize = 150;

    [TestMethod]
    public void Mama_KeptSteps_FollowTheDocumentedLayout()
    {
        BarHub barHub = new(CacheSize);
        MamaHub hub = barHub.ToMamaHub();
        barHub.Add(Bars.Take(200).ToList());

        byte[] steps = ExpectedSteps(hub, 6, [
            "Age", "Pr", "Sm", "Dt", "Pd", "Q1", "I1", "Q2", "I2", "Re", "Im", "Ph", "Mama", "Fama"]);

        StateOf(barHub.CaptureSnapshot(), hub.SnapshotLineage)
            .Should().Equal([.. BitConverter.GetBytes(6), .. steps]);
    }

    [TestMethod]
    public void HtTrendline_KeptSteps_FollowTheDocumentedLayout()
    {
        BarHub barHub = new(CacheSize);
        HtTrendlineHub hub = barHub.ToHtTrendlineHub();
        barHub.Add(Bars.Take(210).ToList());

        byte[] steps = ExpectedSteps(hub, 50, [
            "Pr", "Sp", "Dt", "Pd", "Q1", "I1", "Q2", "I2", "Re", "Im", "Sd", "It"]);
        int age = (int)Field(Steps(hub)[0]!, "Age");

        age.Should().BePositive();
        StateOf(barHub.CaptureSnapshot(), hub.SnapshotLineage)
            .Should().Equal([.. BitConverter.GetBytes(age), .. BitConverter.GetBytes(50), .. steps]);
    }

    [TestMethod]
    public void Stc_RawK_FollowsTheDocumentedLayout()
    {
        BarHub barHub = new(CacheSize);
        StcHub hub = barHub.ToStcHub();
        barHub.Add(Bars.Take(200).ToList());
        ((StcState)Field(hub, "_boundaryState")).Reset((1.5, 2.5, 3.5));

        StateOf(barHub.CaptureSnapshot(), hub.SnapshotLineage).Should().Equal([
            .. BitConverter.GetBytes(1.5), .. BitConverter.GetBytes(2.5), .. BitConverter.GetBytes(3.5)]);
    }

    [TestMethod]
    public void TradeTickAggregator_ExecutionIds_FollowTheDocumentedLayout()
    {
        DateTime open = new(2024, 1, 2, 9, 30, 0, DateTimeKind.Utc);
        TradeTickHub tickHub = new(3);
        TradeTickAggregatorHub hub = tickHub.ToTradeTickAggregatorHub(TimeSpan.FromMinutes(5));

        for (int i = 0; i < 5; i++)
        {
            tickHub.Add(new TradeTick(open.AddMinutes(i), 100m + i, 10m, $"x{i}"));
        }

        // the two trades pruned from the root, oldest first
        using MemoryStream expected = new();
        using (BinaryWriter writer = new(expected))
        {
            writer.Write(2);
            writer.Write("x0");
            writer.Write(SnapshotCodec.ToStored(open));
            writer.Write("x1");
            writer.Write(SnapshotCodec.ToStored(open.AddMinutes(1)));
        }

        StateOf(tickHub.CaptureSnapshot(), hub.SnapshotLineage).Should().Equal(expected.ToArray());
    }

    private static byte[] StateOf(byte[] snapshot, string? lineage)
        => snapshot.Open().RecordFor(lineage).State;

    private static byte[] ExpectedSteps(object hub, int count, string[] fields)
    {
        List<object> steps = [.. Steps(hub).Cast<object>().Take(count)];
        using MemoryStream stream = new();
        using (BinaryWriter writer = new(stream))
        {
            foreach (object step in steps)
            {
                foreach (string name in fields)
                {
                    object value = Field(step, name);

                    if (value is int whole)
                    {
                        writer.Write(whole);
                    }
                    else
                    {
                        writer.Write((double)value);
                    }
                }
            }
        }

        // fields that held the same values could be swapped unseen
        fields.Select(name => string.Join(",", steps.Select(step => Field(step, name))))
            .Should().OnlyHaveUniqueItems();

        return stream.ToArray();
    }

    private static IList Steps(object hub) => (IList)Field(Field(hub, "_state"), "_steps");

    private static object Field(object target, string name)
        => target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?
            .GetValue(target)
            ?? throw new InvalidOperationException($"{target.GetType().Name} has no field {name}.");
}
