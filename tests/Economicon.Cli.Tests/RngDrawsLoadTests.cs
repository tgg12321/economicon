// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>rng-draws</c> scenario's tick: one 64-bit draw from the stream of every entity the world holds, and
/// the sum they fold into.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class RngDrawsLoadTests
{
    // The tick these tests run. The loop's shape - what it allocates, which stream each entity draws from and
    // how the draws fold - is the same at any size, so a thousand entities prove it and a Debug build's tick
    // costs a few milliseconds. The scenario's own million a tick is pinned by the slow test below and by
    // EngineSuiteTests.
    private const int Entities = 1_000;

    // The sum one tick of each number folds, at Entities entities and at the scenario's own million. All four
    // were computed by a reference written from squares64's listing, T1's fold and T10's ID layout rather
    // than read off this loop (tmp/t14/reference.py, work/m1-rng-ids/progress.md, T14), and are the same on
    // every machine: every step of a draw is 64-bit integer arithmetic.
    private const ulong SumOfTheFirstTick = 0xBE13922EA0E00EE4;
    private const ulong SumOfTheFirstTwoTicks = 0x836D088162C3FA02;
    private const ulong ScenarioSumOfTheFirstTick = 0x040DC15DDA0D72FD;
    private const ulong ScenarioSumOfTheFirstTwoTicks = 0x65B41F9B07A45A31;

    // Enough runs that a byte allocated once a tick shows, and few enough to stay well inside the second.
    private const int WarmUpTicks = 1;
    private const int MeasuredTicks = 2;

    [Test]
    public void RunTick_OneTick_FoldsOneDrawFromEveryEntitysOwnStream()
    {
        var load = new RngDrawsLoad(Entities);

        load.RunTick(tick: 0);

        Assert.That(load.Accumulated, Is.EqualTo(SumOfTheFirstTick));
    }

    [Test]
    public void RunTick_ASecondTick_DrawsThatTicksOwnNumbersAndNotTheFirstsAgain()
    {
        var load = new RngDrawsLoad(Entities);

        load.RunTick(tick: 0);
        load.RunTick(tick: 1);

        // A loop that keyed its streams by anything but its own tick number would fold the first tick's draws
        // twice.
        Assert.That(load.Accumulated, Is.EqualTo(SumOfTheFirstTwoTicks));
        Assert.That(load.Accumulated, Is.Not.EqualTo(unchecked(2 * SumOfTheFirstTick)));
    }

    // The scenario's own size, which the parameterless constructor is for: the draws the benchmark really
    // takes, and the ones CI compares across the three machines.
    [Test]
    [Category("Slow")]
    public void RunTick_AtTheScenariosOwnSize_FoldsTheMillionDrawsOfEachTicksOwnStreams()
    {
        var load = new RngDrawsLoad();

        load.RunTick(tick: 0);
        Assert.That(load.Accumulated, Is.EqualTo(ScenarioSumOfTheFirstTick));

        load.RunTick(tick: 1);
        Assert.That(load.Accumulated, Is.EqualTo(ScenarioSumOfTheFirstTwoTicks));
    }

    [Test]
    public void Accumulated_BeforeAnyTick_IsZero()
    {
        var load = new RngDrawsLoad(Entities);

        Assert.That(load.Accumulated, Is.Zero);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_ATickOfNoDraws_ThrowsNamingTheEntitiesATickDrawsFor(int entities)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new RngDrawsLoad(entities));

        Assert.That(thrown.ParamName, Is.EqualTo("entities"));
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var load = new RngDrawsLoad(Entities);

        // The tick runs on this thread alone, so this thread's count is every byte it allocated. The entities
        // and their IDs are made in the constructor, which is setup and not a tick.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => load.RunTick(tick));

        Assert.That(allocated, Is.Zero);

        // The sum of all three ticks: proof the measured loop really ran and was not elided.
        Assert.That(load.Accumulated, Is.Not.Zero);
    }
}
