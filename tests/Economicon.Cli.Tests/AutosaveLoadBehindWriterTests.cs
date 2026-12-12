// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What an <c>autosave-load</c> run does when the thread its saves are written on cannot keep up with the
/// save interval, which is what a machine of few cores running the load's eight tick workers does to it: it
/// must still take every save it says it takes, because the pass judges itself on having written them
/// (work/m2-snapshots/goal.md, <c>autosave-load</c>, "Loads back": each of the ten snapshots restores).
/// </summary>
public class AutosaveLoadBehindWriterTests
{
    private const int Entities = 400;
    private const int ChurnPerTick = 40;
    private const int FieldRows = 64;
    private const int ChunkSize = 16;
    private const int Threads = 2;
    private const int GridWidth = 8;
    private const int GridHeight = 4;

    // The suite's own shape at a size the fast tier can run: a warm-up of three autosaves and measured ticks
    // of ten (EngineSuite.AutosaveLoad.cs).
    private const int WarmUpTicks = 30;
    private const int MeasuredTicks = 100;
    private const int SaveEveryTicks = 10;
    private const int SaveCount = (WarmUpTicks + MeasuredTicks) / SaveEveryTicks;

    private const int ChunkBytes = 64;

    // The bug this catches is the suite's pool being sized by what the writing thread manages on the owner's
    // PC: with fewer copies than the run has saves, a writer that falls behind has the run's later saves
    // refused and the run saves less than it says. That is what failed on the four-core CI runner, where 3 of
    // 13 autosaves were refused and 10 written while the saves on this PC never were (progress.md, T11).
    [Test]
    public void TheSuitesAutosaveLoadScenario_PoolsACopyForEverySaveItsRunTakes()
    {
        var saves = (EngineSuite.AutosaveLoadWarmUpTicks + EngineSuite.AutosaveLoadMeasuredTicks)
            / EngineSuite.AutosaveLoadSaving.EveryTicks;

        Assert.That(EngineSuite.AutosaveLoadSaving.PooledCopies, Is.EqualTo(saves));
    }

    // Why that is the rule: a run of the same shape whose writing thread writes nothing at all until it is
    // let go still takes all thirteen of its saves and writes every one. With a pool of fewer copies this
    // run loses the saves asked for after the pool filled.
    [Test]
    public void RunTick_WhileTheWritingThreadIsHeld_RefusesNoSaveAndWritesEveryOneOnceItIsLet()
    {
        using var gate = new ManualResetEventSlim(initialState: false);
        using var jobs = new JobScheduler(Threads);
        using var load = new AutosaveLoad(
            TimeProvider.System,
            jobs,
            new AutosaveLoadRun(
                new CoreLoadModule(Entities, ChurnPerTick, FieldRows),
                new AutosaveLoadModule(GridWidth, GridHeight),
                Threads,
                ChunkSize,
                WarmUpTicks,
                MeasuredTicks),
            new AutosaveSaving(
                EveryTicks: SaveEveryTicks,
                PooledCopies: SaveCount,
                ChunkSizeBytes: ChunkBytes,
                MaxChunkBytes: ChunkBytes,
                MaxUncompressedBytes: 1 << 20),
            () => new HeldSaveStream(gate));

        for (var tick = 0; tick < WarmUpTicks + MeasuredTicks; tick++)
        {
            load.RunTick(tick);
        }

        var takenWhileHeld = load.SavesTaken;
        gate.Set();
        var counts = load.Counts();

        Assert.Multiple(() =>
        {
            Assert.That(takenWhileHeld, Is.EqualTo(SaveCount), "saves taken while the writer wrote none");
            Assert.That(counts["savesRefused"], Is.Zero, "saves refused");
            Assert.That(counts["savesWritten"], Is.EqualTo(SaveCount), "saves written");
        });
    }
}
