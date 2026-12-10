// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The <c>schedule-load</c> scenario as a world runs it: two hundred systems that do nothing, so everything
/// a tick of its world costs is the world's own per-system work - the log context, a zone, a clock reading
/// and the tick's metric sample.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation, and the runtime charges a table
// it shares between threads to whichever thread is calling when another thread's calls fill it
// (work/m1-world-schedule/progress.md, T7).
[NonParallelizable]
public class ScheduleLoadTests
{
    // The scenario's own warm-up (goal.md, *Performance*). The benchmark measures its 10,001 ticks; here they
    // are as many as keep a Debug build's test well inside the fast tier's second on a loaded machine.
    private const int WarmUpTicks = 100;
    private const int MeasuredTicks = 100;

    // The phases a module may register a system in, in the order a tick runs them: every one but the engine's
    // own ApplyStructuralChanges.
    private static readonly SystemPhase[] Phases =
    [
        SystemPhase.ApplyCommands,
        SystemPhase.PreUpdate,
        SystemPhase.Update,
        SystemPhase.PostUpdate,
        SystemPhase.Publish,
    ];

    [Test]
    public void Build_OfTheScheduleLoadModule_SpreadsItsSystemsOverTheFivePhasesAModuleMayUse()
    {
        var world = TheWorld();

        var phases = Enumerable.Range(0, world.SystemCount).Select(world.GetPhase);

        Assert.That(world.SystemCount, Is.EqualTo(ScheduleLoadModule.Systems + 1));

        // Evenly: the phases in the order a tick runs them, forty systems in each, after the engine's command
        // step, which is the first system of every world.
        Assert.That(
            phases,
            Is.EqualTo(Phases
                .SelectMany(phase => Enumerable.Repeat(phase, ScheduleLoadModule.Systems / Phases.Length))
                .Prepend(SystemPhase.ApplyCommands)));
    }

    [Test]
    public void Build_OfTheScheduleLoadModule_RunsEachChainedPairLaterSystemFirstAndThePairsByTheirIds()
    {
        var world = TheWorld();

        var scheduled = Enumerable.Range(0, world.SystemCount).Select(order => world.GetSystem(order).ToString());

        // Within a phase, every second system runs after the one before it in that phase, which turns the
        // pair around: the later ID of a pair first, and the pairs themselves in ID order, because nothing
        // orders one pair against another (goal.md, *Done when*, "Systems, phases and one order").
        var inRunOrder = Phases
            .Select((_, phase) => phase)
            .SelectMany(phase => PairsOfAPhase().Select(at => $"engine:system{(at * Phases.Length) + phase:D3}"));
        Assert.That(scheduled, Is.EqualTo(inRunOrder.Prepend(DiagWorld.CommandStep)));
    }

    [Test]
    public void Advance_AfterWarmUp_AllocatesNothing()
    {
        // Small rings, wrapped many times over, and a log nothing is written to.
        var profiler = new Profiler(TimeProvider.System, capacity: 64) { Capturing = true };
        using var metrics = new MetricSampler(capacity: 64);
        using var output = new LineCountingStream();
        using var log = new JsonLinesLog(output, world: 1, LogLevel.Information);
        var world = TheWorld(profiler, metrics, log, timedTicks: 8);

        // The tick runs on this thread alone, so this thread's count is every byte it allocated.
        var allocated = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => world.Advance());

        const int Ticks = WarmUpTicks + MeasuredTicks;
        Assert.That(allocated, Is.Zero);

        // The world's zone around each of its systems and around the engine's command step, every tick: the
        // ticks really ran, and the systems in them did nothing else.
        Assert.That(profiler.ZonesClosed, Is.EqualTo((long)Ticks * (ScheduleLoadModule.Systems + 1)));
        Assert.That(metrics.GetTick(metrics.SampleCount - 1), Is.EqualTo(Ticks - 1));
        Assert.That(output.Lines, Is.Zero);
    }

    // The positions within a phase in the order they run: each pair turned around by its constraint.
    private static IEnumerable<int> PairsOfAPhase() =>
        Enumerable.Range(0, ScheduleLoadModule.Systems / (Phases.Length * 2))
            .SelectMany(pair => new[] { (pair * 2) + 1, pair * 2 });

    private static World TheWorld() =>
        TheWorld(
            new Profiler(TimeProvider.System, capacity: 4),
            new MetricSampler(capacity: 4),
            new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            timedTicks: 1);

    private static World TheWorld(
        Profiler profiler, MetricSampler metrics, JsonLinesLog log, int timedTicks) =>
        new WorldBuilder([new ScheduleLoadModule()])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Profiler = profiler,

            // No system of this world splits its work: a scheduler of the calling thread alone makes no
            // thread, so nothing is left to dispose.
            Jobs = new JobScheduler(threadCount: 1),
            ChunkSize = 1,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = timedTicks,
        }.Build();
}
