// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>serialize-load</c> scenario's tick: a thousand command-sized records written through the writer
/// the build generated for them, into a buffer the load keeps, and every one read back.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class SerializeLoadTests
{
    // Design section 4.7's header (command type, player and sequence at 4 bytes each, the target tick at 8)
    // and the 32-byte payload the goal names (work/m2-binary-format/goal.md, *Performance*).
    private const int HeaderBytes = 20;
    private const int PayloadBytes = 32;

    // Enough runs that a byte allocated once a tick shows, and few enough to stay well inside the second.
    private const int WarmUpTicks = 2;
    private const int MeasuredTicks = 8;

    [Test]
    public void RunTick_OneTick_WritesAThousandRecordsOfAHeaderAndAThirtyTwoBytePayload()
    {
        var load = new SerializeLoad();

        load.RunTick(tick: 0);

        Assert.That(SerializeLoad.RecordsPerTick, Is.EqualTo(1_000));
        Assert.That(load.Written.Length, Is.EqualTo(SerializeLoad.RecordsPerTick * (HeaderBytes + PayloadBytes)));
    }

    [Test]
    public void RunTick_ATick_WritesRecordsInTheirSequenceEachStampedWithThatTick()
    {
        var load = new SerializeLoad();

        load.RunTick(tick: 7);

        // Read here through the generated reader, apart from the load's own reading: what the tick left in
        // its buffer is a thousand whole records and nothing after them.
        var records = RecordsIn(load.Written);
        Assert.That(records, Has.Length.EqualTo(SerializeLoad.RecordsPerTick));
        Assert.That(records.Select(static record => record.TargetTick), Is.All.EqualTo(7));
        Assert.That(
            records.Select(static record => record.Sequence), Is.EqualTo(Enumerable.Range(0, records.Length)));
    }

    [Test]
    public void RunTick_ATick_WritesNoTwoRecordsAlikeAndNoPayloadAlike()
    {
        var load = new SerializeLoad();

        load.RunTick(tick: 0);

        // Were two records the same bytes, a reader that read one in the other's place would go unseen by
        // the tick's own check of what it read back.
        var records = RecordsIn(load.Written);
        Assert.That(records, Is.Unique);
        Assert.That(records.Select(static record => record.Payload), Is.Unique);
        Assert.That(records.Select(static record => record.Payload.Subject), Has.None.EqualTo(default(EntityId)));
    }

    [Test]
    public void RecordsReadBack_AfterEveryTick_IsAThousandMore()
    {
        var load = new SerializeLoad();
        Assert.That(load.RecordsReadBack, Is.Zero);

        load.RunTick(tick: 0);
        Assert.That(load.RecordsReadBack, Is.EqualTo(SerializeLoad.RecordsPerTick));

        load.RunTick(tick: 1);
        Assert.That(load.RecordsReadBack, Is.EqualTo(2 * SerializeLoad.RecordsPerTick));
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var load = new SerializeLoad();

        // The tick runs on this thread alone, so this thread's count is every byte it allocated. The records
        // are made in the constructor and the writer's buffer grows to its full size in the first tick,
        // which is warm-up: from then on a tick writes into the buffer it already has.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => load.RunTick(tick));

        Assert.That(allocated, Is.Zero);

        // Every record of all ten ticks: proof the measured loop really ran and was not elided.
        Assert.That(load.RecordsReadBack, Is.EqualTo((WarmUpTicks + MeasuredTicks) * SerializeLoad.RecordsPerTick));
    }

    private static SerializeLoadRecord[] RecordsIn(ReadOnlySpan<byte> written)
    {
        var reader = new ByteReader(written);
        var records = new List<SerializeLoadRecord>();
        while (reader.Remaining > 0)
        {
            records.Add(SerializeLoadRecord.Read(ref reader));
        }

        return [.. records];
    }
}
