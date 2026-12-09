// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>hash-load</c> scenario's tick: every row of a table store written and the store hashed, and the
/// hash asked of a second table store that no tick writes.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class HashLoadTests
{
    // The tick these tests run. What the loop allocates, what it writes and what it hashes are the same at
    // any size, so a thousand rows prove them and a Debug build's tick costs microseconds. The scenario's own
    // million rows are pinned by the slow test below and by EngineSuiteTests.
    private const int Rows = 1_000;

    // The written store's hash after a tick of each number, and the hash of the store no tick writes, at
    // Rows rows and at the scenario's own million. All were computed by a scratch program that lays the
    // table's byte form out itself - the header by hand, every value as eight little-endian bytes - and
    // hands the bytes to the package (tmp/t4/Reference, work/m1-table-stores-hashing/progress.md, T4), rather
    // than read off this loop or the table store, and are the same on every machine: CI holds Windows, Linux
    // and macOS ARM64 to them.
    private const ulong HashAfterTheFirstTick = 0x93B71E0D7957EA58;
    private const ulong HashAfterTheSecondTick = 0xC6326EDBCEF26F15;
    private const ulong HashAfterTheThirdTick = 0x7464B76375F3EBC7;
    private const ulong HashOfTheUnwrittenStore = 0xC8CC42D234F4BAFB;
    private const ulong ScenarioHashAfterTheFirstTick = 0xFCA69FA6E4A7B6D0;
    private const ulong ScenarioHashAfterTheSecondTick = 0x6D902E527911B67B;
    private const ulong ScenarioHashOfTheUnwrittenStore = 0xE5FA2825BD257B67;

    // Enough runs that a byte allocated once a tick shows, and few enough to stay well inside the second.
    private const int WarmUpTicks = 1;
    private const int MeasuredTicks = 2;

    [Test]
    public void RunTick_OneTick_HashesTheTableStoreOfEveryRowItWrote()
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

    // The store no tick writes: every tick is given its hash, and no tick makes it hash. A skip that broke
    // would count one hash a tick here, and cost the scenario a second 32 MB a tick.
    [Test]
    public void RunTick_EveryTick_IsGivenTheHashOfTheStoreNoTickWrites_AndNeverHashesThatStore()
    {
        var load = new HashLoad(Rows);

        load.RunTick(tick: 0);
        load.RunTick(tick: 1);
        load.RunTick(tick: 2);

        Assert.That(load.UnwrittenStoreHash, Is.EqualTo(HashOfTheUnwrittenStore));
        Assert.That(load.UnwrittenStoreHashCount, Is.Zero);
        Assert.That(load.LastHash, Is.EqualTo(HashAfterTheThirdTick));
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
        Assert.That(load.UnwrittenStoreHash, Is.EqualTo(ScenarioHashOfTheUnwrittenStore));
        Assert.That(load.UnwrittenStoreHashCount, Is.Zero);
    }

    [Test]
    public void LastHashAndUnwrittenStoreHash_BeforeAnyTick_AreZero()
    {
        var load = new HashLoad(Rows);

        Assert.That(load.LastHash, Is.Zero);
        Assert.That(load.UnwrittenStoreHash, Is.Zero);
        Assert.That(load.UnwrittenStoreHashCount, Is.Zero);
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

        // The tick runs on this thread alone, so this thread's count is every byte it allocated. The two
        // table stores are made in the constructor, which is setup and not a tick.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, tick => load.RunTick(tick));

        Assert.That(allocated, Is.Zero);

        // The third tick's hash: proof the measured ticks really ran and were not elided.
        Assert.That(load.LastHash, Is.EqualTo(HashAfterTheThirdTick));
    }
}
