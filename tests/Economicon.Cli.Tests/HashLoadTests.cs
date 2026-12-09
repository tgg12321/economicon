// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>hash-load</c> scenario's tick: every cell of a table's worth of 8-byte values written, and the
/// state hash of all of them.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class HashLoadTests
{
    // The tick these tests run. What the loop allocates, what it writes and what it hashes are the same at
    // any size, so a thousand rows prove them and a Debug build's tick costs microseconds. The scenario's own
    // million rows are pinned by the slow test below and by EngineSuiteTests.
    private const int Rows = 1_000;

    // The hash after a tick of each number, at Rows rows and at the scenario's own million. All four were
    // computed by a scratch program that lays every cell out as eight little-endian bytes itself and hands
    // them to the package (tmp/t1, work/m1-table-stores-hashing/progress.md, T1), rather than read off this
    // loop, and are the same on every machine: CI holds Windows, Linux and macOS ARM64 to them.
    private const ulong HashAfterTheFirstTick = 0x42A75DA6C08A0900;
    private const ulong HashAfterTheSecondTick = 0x6E12A8A3630E0B90;
    private const ulong ScenarioHashAfterTheFirstTick = 0x79DE305D92A9BD63;
    private const ulong ScenarioHashAfterTheSecondTick = 0xFEEC13A74E16FEBC;

    // Enough runs that a byte allocated once a tick shows, and few enough to stay well inside the second.
    private const int WarmUpTicks = 1;
    private const int MeasuredTicks = 2;

    [Test]
    public void RunTick_OneTick_HashesEveryCellItWroteAsLittleEndianBytes()
    {
        var load = new HashLoad(Rows);

        load.RunTick(tick: 0);

        Assert.That(load.LastHash, Is.EqualTo(HashAfterTheFirstTick));
    }

    [Test]
    public void RunTick_ASecondTick_WritesThatTicksOwnValuesAndHashesThem()
    {
        var load = new HashLoad(Rows);

        load.RunTick(tick: 0);
        load.RunTick(tick: 1);

        // A tick that wrote nothing, or hashed before it wrote, would leave the first tick's hash.
        Assert.That(load.LastHash, Is.EqualTo(HashAfterTheSecondTick));
    }

    // The scenario's own size, which the parameterless constructor is for: the 32 MB the benchmark really
    // hashes, and the hashes CI compares across the three machines.
    [Test]
    [Category("Slow")]
    public void RunTick_AtTheScenariosOwnSize_HashesTheThirtyTwoMegabytesOfEachTick()
    {
        var load = new HashLoad();

        load.RunTick(tick: 0);
        Assert.That(load.LastHash, Is.EqualTo(ScenarioHashAfterTheFirstTick));

        load.RunTick(tick: 1);
        Assert.That(load.LastHash, Is.EqualTo(ScenarioHashAfterTheSecondTick));
    }

    [Test]
    public void LastHash_BeforeAnyTick_IsZero()
    {
        var load = new HashLoad(Rows);

        Assert.That(load.LastHash, Is.Zero);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_ATableOfNoRows_ThrowsNamingTheRows(int rows)
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => new HashLoad(rows));

        Assert.That(thrown.ParamName, Is.EqualTo("rows"));
    }

    [Test]
    public void RunTick_AfterWarmUp_AllocatesNothing()
    {
        var load = new HashLoad(Rows);

        // The tick runs on this thread alone, so this thread's count is every byte it allocated. The cells
        // are made in the constructor, which is setup and not a tick.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => load.RunTick(tick));

        Assert.That(allocated, Is.Zero);

        // The third tick's hash: proof the measured ticks really ran and were not elided.
        Assert.That(load.LastHash, Is.Not.EqualTo(HashAfterTheSecondTick).And.Not.Zero);
    }
}
