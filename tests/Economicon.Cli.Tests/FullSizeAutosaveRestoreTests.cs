// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// That the autosave scenario's saves load back at the size the scenario runs at: a pass of
/// <c>engine:autosave-load</c> with the scenario's own world, ticks, saving numbers and read limits, whose
/// ten measured saves are kept rather than written to nowhere, each read back and restored, and each
/// restored state compared with the hash the run recorded at the tick it was saved at (goal.md,
/// <c>autosave-load</c>, "Loads back").
/// </summary>
/// <remarks>
/// The small pass of BenchAutosaveLoadReportTests proves the same of a 400-entity world whose snapshot is
/// under a megabyte. What only this size reaches is the save as the scenario really writes it: 36.5 MB over
/// 140 chunks, against the read limits the scenario sets.
/// </remarks>
public class FullSizeAutosaveRestoreTests
{
    private static readonly int MeasuredSaves =
        EngineSuite.AutosaveLoadMeasuredTicks / EngineSuite.AutosaveLoadSaving.EveryTicks;

    // The bug this catches is a full-size save that cannot be read back or does not restore the state it was
    // taken from: a snapshot past the scenario's own chunk or uncompressed limits, or a store whose bytes do
    // not survive the round trip at a size the small pass never reaches.
    [Test]
    [Category("Slow")]
    public void EverySaveOfTheAutosaveScenarioAtItsOwnSize_RestoresToTheWorldOfItsOwnTick()
    {
        using var jobs = new JobScheduler(EngineSuite.CoreLoadThreads);
        using var load = TheScenariosOwnPass(jobs);
        var saves = load.Saves();
        var restored = new (long Tick, ulong Hash)[saves.Count];
        var ofTheRun = new (long Tick, ulong Hash)[saves.Count];

        for (var save = 0; save < saves.Count; save++)
        {
            var written = load.SaveStream(save);
            written.Position = 0;
            var saved = load.ReadBack(written);
            saved.RestoreInto(load.World);
            restored[save] = (load.World.Tick, load.World.FinalStateHash());
            ofTheRun[save] = (saves[save].Tick, load.StateHashAtSave(save));

            // So a run of this proof shows what it compared, not only that it held (visibility rule).
            TestContext.Out.WriteLine(FormattableString.Invariant(
                $"save {save}: tick {saves[save].Tick}, {saves[save].UncompressedBytes} bytes in {saves[save].CompressedBytes} written, restored 0x{restored[save].Hash:X16} against 0x{ofTheRun[save].Hash:X16}"));
        }

        Assert.Multiple(() =>
        {
            Assert.That(load.Faults(), Is.Empty, "what the run found wrong with its own saves");
            Assert.That(saves, Has.Count.EqualTo(MeasuredSaves), "the measured saves the scenario takes");
            Assert.That(restored, Is.EqualTo(ofTheRun));
        });
    }

    // The scenario's own pass, with its measured saves kept in memory so they can be read back: econ bench
    // writes them to nowhere, since what it measures is the tick and the writing thread and not a disk
    // (EngineSuite.AutosaveLoad.cs).
    private static AutosaveLoad TheScenariosOwnPass(JobScheduler jobs)
    {
        var load = new AutosaveLoad(
            TimeProvider.System,
            jobs,
            new AutosaveLoadRun(
                new CoreLoadModule(),
                new AutosaveLoadModule(),
                EngineSuite.CoreLoadThreads,
                CoreLoadModule.ScenarioChunkSize,
                EngineSuite.AutosaveLoadWarmUpTicks,
                EngineSuite.AutosaveLoadMeasuredTicks),
            EngineSuite.AutosaveLoadSaving,
            static () => new MemoryStream());
        for (var tick = 0; tick < EngineSuite.AutosaveLoadWarmUpTicks + EngineSuite.AutosaveLoadMeasuredTicks; tick++)
        {
            load.RunTick(tick);
        }

        return load;
    }
}
