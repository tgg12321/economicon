// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ bench</c> reports for a scenario that runs a world: the systems in the order they ran, each
/// with its ID, its phase and the median, 99th percentile and maximum of its own ticks. The whole of it is in
/// the JSON; the text report says how many systems there were and the slowest few. Measured on a clock whose
/// every reading is a microsecond later, so every number below is the same on every machine.
/// </summary>
// Apart from the fixtures that run in parallel: a measured pass reads its own byte count (TestBench).
[NonParallelizable]
public class BenchSystemTimesTests
{
    private const string Scenario = "test:world";

    private const string FileName = "baselines.jsonl";

    // What each of the world's three systems adds to the clock, and what its tick therefore reads as. The
    // world reads the clock three times for each system - the zone it opens, the zone it closes and the
    // boundary that ends the system's span - and each reading is a microsecond later, so a system that moves
    // the clock on by 7 took 10 (World.Advance; Profiler.OpenZone).
    private const long FirstAdvance = 7;
    private const long SecondAdvance = 17;
    private const long ThirdAdvance = 27;
    private const long ClockReadingsPerSystem = 3;

    private const long FirstNanoseconds = (FirstAdvance + ClockReadingsPerSystem) * 1_000;
    private const long SecondNanoseconds = (SecondAdvance + ClockReadingsPerSystem) * 1_000;
    private const long ThirdNanoseconds = (ThirdAdvance + ClockReadingsPerSystem) * 1_000;

    // A hundred microseconds more on one tick each, so the three numbers a system reports are three
    // different numbers: the first system's long tick is a warm-up tick, which the report may not count, and
    // the third's is the last measured one, which is its maximum and not its 99th percentile (the 99th of a
    // hundred ticks by nearest rank is the second longest).
    private const long ALongTick = 100;

    // The world numbers its ticks from the first warm-up tick, and no tick has this number.
    private const long TheFirstWarmUpTick = 0;
    private const long NoLongTick = -1;

    private const long ThirdsLongestNanoseconds = ThirdNanoseconds + (ALongTick * 1_000);

    // The engine's command step, the first system of every world: it has no commands to apply here, so all
    // it takes is the world's three readings around it.
    private const string CommandStep = "engine:apply-commands";
    private const long CommandStepNanoseconds = ClockReadingsPerSystem * 1_000;

    // One tick of the world: the reading the world takes before its first system, the command step, the
    // three systems above, and the reading the measurement itself takes before the tick.
    private const long TickNanoseconds =
        CommandStepNanoseconds + FirstNanoseconds + SecondNanoseconds + ThirdNanoseconds + 1_000 + 1_000;

    [Test]
    public void BenchJson_AScenarioThatRunsAWorld_HoldsEverySystemInRunOrderWithItsPhaseAndItsOwnNumbers()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine, Scenario, new ScenarioBaseline(TickNanoseconds, TickNanoseconds, TickNanoseconds));
        using var world = new TimedWorldScenario();

        var run = TestBench.Run(["bench", "test", "--json", "--baselines", path], clock => [world.Scenario(clock)]);

        Assert.That(run.Error, Is.Empty);
        using var report = JsonDocument.Parse(run.Output);
        var systems = report.RootElement.GetProperty("scenarios").EnumerateArray().Single()
            .GetProperty("systems").EnumerateArray().ToArray();
        Assert.That(systems, Has.Length.EqualTo(4));
        Assert.Multiple(() =>
        {
            // In the order the world ran them: the engine's command step, then the phases' order, not the
            // order the module registered them in.
            Assert.That(Reported(systems[0]), Is.EqualTo((CommandStep, "ApplyCommands", CommandStepNanoseconds)));
            Assert.That(Reported(systems[1]), Is.EqualTo(("test:first", "PreUpdate", FirstNanoseconds)));
            Assert.That(Reported(systems[2]), Is.EqualTo(("test:second", "Update", SecondNanoseconds)));
            Assert.That(Reported(systems[3]), Is.EqualTo(("test:third", "Publish", ThirdNanoseconds)));

            // The third system's last measured tick is a hundred microseconds longer, which is its maximum
            // and neither its median nor its 99th percentile.
            Assert.That(systems[3].GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(ThirdNanoseconds));
            Assert.That(
                systems[3].GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(ThirdsLongestNanoseconds));

            // The first system's long tick is a warm-up tick, so none of its three numbers knows about it:
            // the world keeps the measured ticks alone.
            Assert.That(systems[1].GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(FirstNanoseconds));
            Assert.That(systems[1].GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(FirstNanoseconds));
        });
        Assert.That(run.ExitCode, Is.Zero);
    }

    [Test]
    public void Bench_AScenarioThatRunsAWorld_SaysHowManySystemsItHadAndWhichWereSlowest()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine, Scenario, new ScenarioBaseline(TickNanoseconds, TickNanoseconds, TickNanoseconds));
        using var world = new TimedWorldScenario();

        var run = TestBench.Run(["bench", "test", "--baselines", path], clock => [world.Scenario(clock)]);

        Assert.That(run.Error, Is.Empty);

        // The text report stays bounded however many systems a world has: the count, and the slowest few by
        // median, slowest first. The JSON above carries every one of them. The whole line is read, to the end
        // of it, because what the line does not say is the point of it.
        Assert.That(
            run.Output,
            Does.Contain(
                $"        systems 4, slowest by median: test:third (Publish) {ThirdNanoseconds} ns, "
                + $"test:second (Update) {SecondNanoseconds} ns, test:first (PreUpdate) {FirstNanoseconds} ns"
                + Environment.NewLine));
        Assert.That(run.ExitCode, Is.Zero);
    }

    [Test]
    public void BenchJson_AScenarioThatRunsNoWorld_HasNoSystemsOfItsOwn()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));

        var run = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path],
            clock => [TestBench.FiftyMicrosecondTicks(clock, "test:one")]);

        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios").EnumerateArray().Single();

        // A scenario that runs no world says nothing about systems, and the text report says nothing either.
        Assert.That(scenario.TryGetProperty("systems", out var systems), Is.True);
        Assert.That(systems.ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(run.ExitCode, Is.Zero);
    }

    private static (string Id, string Phase, long Median) Reported(JsonElement system) =>
        (system.GetProperty("system").GetString() ?? "",
            system.GetProperty("phase").GetString() ?? "",
            system.GetProperty("medianNanoseconds").GetInt64());

    /// <summary>
    /// A scenario whose tick is one tick of a world of three systems, each moving the clock on by a known
    /// amount: a mod's world scenario is declared the same way, through the public API of Economicon.Core and
    /// Economicon.Sim alone.
    /// </summary>
    private sealed class TimedWorldScenario : IDisposable
    {
        private MetricSampler? _metrics;
        private World? _world;

        public BenchmarkScenario Scenario(FakeClock clock) =>
            new(BenchSystemTimesTests.Scenario, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
                _ => Start(clock))
            {
                // The world keeps the measured ticks' times, so once the warm-up has rolled through the ring
                // it holds exactly the ticks the report judges.
                Systems = () => _world is { } world ? WorldSystemTimes.Of(world) : [],
            };

        public void Dispose() => _metrics?.Dispose();

        private Action<long> Start(FakeClock clock)
        {
            var metrics = new MetricSampler(capacity: 8);
            var world = new WorldBuilder([new ClockModule(clock)])
            {
                Seed = new WorldSeed(1),
                Time = clock,
                Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
                Metrics = metrics,

                // Capturing, so the world's zone around each system reads the clock as a system's own
                // time is counted here: twice a system, when it opens and when it closes.
                Profiler = new Profiler(clock, capacity: 8) { Capturing = true },

                // No system of this world splits its work: a scheduler of the calling thread alone makes no
                // thread, so nothing is left to dispose.
                Jobs = new JobScheduler(threadCount: 1),
                ChunkSize = 1,
                MaximumLiveEntityIds = 1,
                TimedTickCapacity = TestBench.MeasuredTicks,
            }.Build();

            // A pass of its own for every start, as the engine's suite has: the sampler holds its meters
            // until it is disposed, so the pass before this one goes now.
            _metrics?.Dispose();
            _metrics = metrics;
            _world = world;

            return _ => world.Advance();
        }
    }

    // Three systems in three phases, registered in the order the world does not run them in.
    private sealed class ClockModule(FakeClock clock) : IModule
    {
        public NamespacedId Id { get; } = new("test:clock");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
            builder.AddSystem(new SystemDeclaration(
                new NamespacedId("test:third"),
                SystemPhase.Publish,
                new ClockSystem(clock, ThirdAdvance, TestBench.LastTick)));
            builder.AddSystem(new SystemDeclaration(
                new NamespacedId("test:first"),
                SystemPhase.PreUpdate,
                new ClockSystem(clock, FirstAdvance, TheFirstWarmUpTick)));
            builder.AddSystem(new SystemDeclaration(
                new NamespacedId("test:second"),
                SystemPhase.Update,
                new ClockSystem(clock, SecondAdvance, NoLongTick)));
        }
    }

    // A system whose whole work is to let a known amount of time pass: the same amount every tick, but a
    // hundred microseconds more on the one tick it is told to be slow on.
    private sealed class ClockSystem(FakeClock clock, long microseconds, long slowOnTick) : ISystem
    {
        public void Run(in SystemContext context) =>
            clock.Advance(context.Tick == slowOnTick ? microseconds + ALongTick : microseconds);
    }
}
