// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// A tick of the multi-slot scenario with a mark from every player slot: submitting each to the session,
/// sending it over the loopback, gathering the tick's turn, delivering it, applying it and recording it in the
/// run's own log and in its replay, whose checkpoint every one of these ticks is, all without allocating a
/// byte. Every tick of every run takes this path (principle 6), so a byte here is a collection during play -
/// the hitch the performance rule forbids (work/m2-play-sessions/goal.md, The multi-slot scenario;
/// work/m2-replays/goal.md, Recording a replay).
/// </summary>
// Allocation.MeasureEveryThread and WorkerBytes each count single threads, so nothing else may run beside
// this fixture.
[NonParallelizable]
public class TurnOrderAllocationTests
{
    private const int WarmUpTicks = 50;
    private const int MeasuredTicks = 200;

    // One tick more than the measurement runs: the last tick a scenario may script an order after is the
    // one before its last, because the turn delay points the order at the tick after it.
    private const int Ticks = WarmUpTicks + MeasuredTicks + 1;

    // The ticks that are given marks: every tick of the measurement, each submitting the orders of the next.
    private const int TicksWithOrders = Ticks - 1;

    private const int Slots = 4;

    // No system of the turn-order world splits its work, so the one thread that calls the tick runs it; the
    // worker is read all the same, so a tick that ever hands work out is measured on that thread too.
    private const int Threads = 1;

    [Test]
    public void AdvanceTick_OfTheMultiSlotScenarioWithAMarkFromEverySlot_AllocatesNothingOnAnyThread()
    {
        using var runs = RunsFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var scenario = ScenarioFile.ReadFrom(scenarios.Write(MarksFromEverySlotEveryTick()));
        using var jobs = new JobScheduler(Threads);
        var workers = new WorkerBytes(jobs, Threads);
        var folder = RunFolder.New(runs.Path, TimeProvider.System);
        using var run = ScenarioRun.Start(
            scenario, ModuleCatalog.OfTheEngine.Build(scenario), folder, TimeProvider.System, jobs,
            writesTrace: false, capturesHitches: false);

        var allocated = Allocation.MeasureEveryThread(
            WarmUpTicks, MeasuredTicks, _ => run.AdvanceTick(), workers.Read);

        run.Finish();
        var replay = TheReplayIn(folder);
        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero);
            Assert.That(allocated.OnOtherThreads, Is.Zero);

            // Nothing was skipped: every measured tick ran, and every tick's marks were submitted, gathered
            // and applied.
            Assert.That(run.TicksRun, Is.EqualTo(WarmUpTicks + MeasuredTicks));
            Assert.That(
                run.Commands.Applied, Is.EqualTo((long)Slots * (WarmUpTicks + MeasuredTicks - 1)));

            // And the replay was being recorded throughout: the scenario hashes every tick, so the measured
            // ticks are checkpoints of the replay, each written as its tick closed.
            Assert.That(replay.Checkpoints, Has.Count.EqualTo(run.TicksRun));
            Assert.That(replay.Checkpoints[^1].Tick, Is.EqualTo(run.TicksRun - 1));
        });
    }

    // The run has not let go of the file yet, so the reader shares it; every byte the run wrote is on it,
    // because the run finished.
    private static Replay TheReplayIn(RunFolder folder)
    {
        using var file = new FileStream(
            folder.PathOf(RunFiles.Replay), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return Replay.ReadFrom(file, new ReplayReadLimits());
    }

    // One mark of each slot after every tick, each slot's its own, so every tick of the measurement applies a
    // turn holding a command from all four slots.
    private static string MarksFromEverySlotEveryTick()
    {
        var orders = new List<string>(TicksWithOrders * Slots);
        for (var tick = 0; tick < TicksWithOrders; tick++)
        {
            for (var slot = 0; slot < Slots; slot++)
            {
                orders.Add(
                    $$"""{ "slot": {{slot}}, "afterTick": {{tick}}, "type": "engine:turn-order-mark", "payload": "{{MarkOf(slot + TurnOrderModule.LowestMark)}}" }""");
            }
        }

        return $$"""
            {
              "formatVersion": 2,
              "name": "test:turn-order-every-slot",
              "modules": [{ "id": "engine:turn-order", "version": "1.0.0" }],
              "seed": 1,
              "ticks": {{Ticks}},
              "slots": {{Slots}},
              "settings": { "checkpointInterval": 1 },
              "commands": [{{string.Join(",\n", orders)}}]
            }
            """;
    }

    // A mark as a scenario file writes a payload: the bytes of the module's own input, in hex
    // (questions.md, A5).
    private static string MarkOf(int mark)
    {
        var bytes = new byte[TurnOrderMark.ByteCount];
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes, mark);
        return Convert.ToHexString(bytes);
    }
}
