// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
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

    // One tick of the world: the reading the world takes before its first system, the three systems above,
    // and the reading the measurement itself takes before the tick.
    private const long TickNanoseconds =
        FirstNanoseconds + SecondNanoseconds + ThirdNanoseconds + 1_000 + 1_000;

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
        Assert.That(systems, Has.Length.EqualTo(3));
        Assert.Multiple(() =>
        {
            // In the order the world ran them: the phases' order, not the order the module registered them in.
            Assert.That(Reported(systems[0]), Is.EqualTo(("test:first", "PreUpdate", FirstNanoseconds)));
            Assert.That(Reported(systems[1]), Is.EqualTo(("test:second", "Update", SecondNanoseconds)));
            Assert.That(Reported(systems[2]), Is.EqualTo(("test:third", "Publish", ThirdNanoseconds)));

            // Every tick of this world costs what the last one did, so each system's three numbers are one
            // number: a report that mixed two systems' times up, or took them over the warm-up ticks as well,
            // would say otherwise.
            Assert.That(systems[2].GetProperty("percentile99Nanoseconds").GetInt64(), Is.EqualTo(ThirdNanoseconds));
            Assert.That(systems[2].GetProperty("maximumNanoseconds").GetInt64(), Is.EqualTo(ThirdNanoseconds));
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
        // median, slowest first. The JSON above carries every one of them.
        Assert.That(
            run.Output,
            Does.Contain(
                $"        systems 3, slowest by median: test:third (Publish) {ThirdNanoseconds} ns, "
                + $"test:second (Update) {SecondNanoseconds} ns, test:first (PreUpdate) {FirstNanoseconds} ns"));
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
                Profiler = new Profiler(clock, capacity: 8),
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
            builder.AddSystem(
                new SystemDeclaration(new NamespacedId("test:third"), SystemPhase.Publish, new ClockSystem(clock, ThirdAdvance)));
            builder.AddSystem(
                new SystemDeclaration(new NamespacedId("test:first"), SystemPhase.PreUpdate, new ClockSystem(clock, FirstAdvance)));
            builder.AddSystem(
                new SystemDeclaration(new NamespacedId("test:second"), SystemPhase.Update, new ClockSystem(clock, SecondAdvance)));
        }
    }

    // A system whose whole work is to let a known amount of time pass.
    private sealed class ClockSystem(FakeClock clock, long microseconds) : ISystem
    {
        public void Run(in SystemContext context) => clock.Advance(microseconds);
    }
}
