// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>entity-ids</c> scenario's tick: a thousand removals and a thousand allocations in an allocator
/// holding a hundred thousand live IDs, and the sum the new IDs fold into.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class EntityIdsLoadTests
{
    // The sums one tick and two ticks fold. Both were computed by a reference written from T10's record of
    // the ID layout and the reuse order rather than read off this loop (tmp/t15/reference.py,
    // work/m1-rng-ids/progress.md, T15), and are the same on every machine: an ID is two integers and the
    // fold is 64-bit addition.
    private const ulong SumOfTheFirstTick = 0x00000BB802F88174;
    private const ulong SumOfTheFirstTwoTicks = 0x0000177005F28988;

    // Enough runs that a byte allocated once a tick shows, and few enough to stay well inside the second.
    private const int WarmUpTicks = 2;
    private const int MeasuredTicks = 8;

    [Test]
    public void RunTick_OneTick_FoldsTheThousandIdsItAllocated()
    {
        var load = new EntityIdsLoad();

        load.RunTick();

        Assert.That(load.Accumulated, Is.EqualTo(SumOfTheFirstTick));
    }

    [Test]
    public void RunTick_ASecondTick_AllocatesFurtherIdsAndNotTheFirstTicksAgain()
    {
        var load = new EntityIdsLoad();

        load.RunTick();
        load.RunTick();

        // A tick that churned the same places as the one before it, or an allocator that handed the same IDs
        // back, would fold the first tick's sum twice.
        Assert.That(load.Accumulated, Is.EqualTo(SumOfTheFirstTwoTicks));
        Assert.That(load.Accumulated, Is.Not.EqualTo(unchecked(2 * SumOfTheFirstTick)));
    }

    [Test]
    public void LiveCount_AfterTheStartAndAfterEveryTick_IsTheHundredThousandTheScenarioHolds()
    {
        var load = new EntityIdsLoad();

        // The start fills the world; from then on every tick removes as many as it allocates, so a tick
        // costs what the next one does and the pass measures one steady shape.
        Assert.That(load.LiveCount, Is.EqualTo(EntityIdsLoad.LiveIds));
        for (var tick = 0; tick < 4; tick++)
        {
            load.RunTick();
            Assert.That(load.LiveCount, Is.EqualTo(EntityIdsLoad.LiveIds));
        }
    }

    [Test]
    public void RunTick_OneTick_ReplacesAThousandOfTheWorldsIdsAndLeavesTheRestAlone()
    {
        var load = new EntityIdsLoad();

        load.RunTick();

        // The start handed every place an ID on its slot's first use, counter 1. A place the tick churned
        // holds the same slot's third use, because the counter is bumped on the removal as well as on the
        // allocation; a place it left alone still holds counter 1.
        var replaced = 0;
        foreach (var id in load.Live)
        {
            Assert.That(id.Reuse, Is.EqualTo(1).Or.EqualTo(3));
            if (id.Reuse == 3)
            {
                replaced++;
            }
        }

        Assert.That(replaced, Is.EqualTo(EntityIdsLoad.ChurnPerTick));
    }

    [Test]
    public void RunTick_AHundredTicks_ReplaceEveryIdTheWorldHoldsExactlyOnceAndNoPlaceTwice()
    {
        var load = new EntityIdsLoad();

        // A thousand places a tick by a stride coprime with the live count: the hundredth tick is the first
        // that could come back to a place the first one touched, and every place has been churned once by
        // then. Were two ticks to churn one place twice, some other place would still be on counter 1.
        for (var tick = 0; tick < EntityIdsLoad.LiveIds / EntityIdsLoad.ChurnPerTick; tick++)
        {
            load.RunTick();
        }

        foreach (var id in load.Live)
        {
            Assert.That(id.Reuse, Is.EqualTo(3));
        }
    }

    [Test]
    [Category("Slow")] // 100,000 live IDs: 1.1 s on CI's macOS runner, over the fast tier's second.
    public void Live_AfterATick_HoldsAHundredThousandDifferentIdsAndNoDefaultOne()
    {
        var load = new EntityIdsLoad();

        load.RunTick();
        load.RunTick();

        // What a world of live IDs must look like however the tick churned it: no place holds the default
        // ID, which no allocator ever hands out, and no two places hold the same one.
        var seen = new HashSet<EntityId>();
        foreach (var id in load.Live)
        {
            Assert.That(id, Is.Not.EqualTo(default(EntityId)));
            Assert.That(seen.Add(id), Is.True, $"two places hold {id}");
        }

        Assert.That(seen, Has.Count.EqualTo(EntityIdsLoad.LiveIds));
    }

    [Test]
    public void Accumulated_BeforeAnyTick_IsZero()
    {
        var load = new EntityIdsLoad();

        Assert.That(load.Accumulated, Is.Zero);
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var load = new EntityIdsLoad();

        // The tick runs on this thread alone, so this thread's count is every byte it allocated. The world's
        // hundred thousand IDs and the allocator's arrays are made in the constructor, which is setup and
        // not a tick.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => load.RunTick());

        Assert.That(allocated, Is.Zero);

        // The sum of all ten ticks: proof the measured loop really ran and was not elided.
        Assert.That(load.Accumulated, Is.Not.Zero);
    }
}
