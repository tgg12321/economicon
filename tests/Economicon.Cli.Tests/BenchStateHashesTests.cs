// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Globalization;
using System.IO.Hashing;
using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ bench</c> reports about the state of a world a scenario ran: the world's final state hash and
/// each store's last hash under the store's ID, each as <c>0x</c> and 16 uppercase hex digits. The whole of
/// it is in the JSON; the text report gives the final state hash and how many stores there were
/// (work/m1-table-stores-hashing/goal.md, *Done when*, item 6).
/// </summary>
// Apart from the fixtures that run in parallel: a measured pass reads its own byte count (TestBench).
[NonParallelizable]
public class BenchStateHashesTests
{
    private const string Scenario = "test:world";
    private const string Ledger = "test:ledger";
    private const string Vault = "test:vault";

    private const string FileName = "baselines.jsonl";

    private const int Rows = 4;

    // One tick of the world on the fake clock, whose every reading is a microsecond later: the three readings
    // around its one system, the one the world takes before it and the one the measurement takes before the
    // tick (BenchSystemTimesTests).
    private const long TickNanoseconds = 5_000;

    // What the ledger's first cell holds when the pass ends: its system writes the number of ticks run.
    private const long TicksOfThePass = TestBench.LastTick + 1;

    [Test]
    public void BenchJson_AScenarioThatRunsAWorld_CarriesItsFinalStateHashAndEveryStoresLastHashByItsId()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine, Scenario, new ScenarioBaseline(TickNanoseconds, TickNanoseconds, TickNanoseconds));
        using var world = new BankWorldScenario();

        var run = TestBench.Run(["bench", "test", "--json", "--baselines", path], clock => [world.Scenario(clock)]);

        Assert.That(run.Error, Is.Empty);
        using var report = JsonDocument.Parse(run.Output);
        var scenario = report.RootElement.GetProperty("scenarios").EnumerateArray().Single();
        var ledger = HashOfATableWhoseFirstValueIs(TicksOfThePass);
        var vault = HashOfATableWhoseFirstValueIs(0);

        // The stores in the order of their IDs, which is the order the final state hash combines them in:
        // the world's own store of its entity IDs first, and the module registered the vault before the
        // ledger.
        Assert.That(
            scenario.GetProperty("storeHashes").GetRawText(),
            Is.EqualTo(
                $"[{{\"store\":\"{NoEntities.StoreId}\",\"hash\":\"{Text(NoEntities.Hash)}\"}},"
                + $"{{\"store\":\"{Ledger}\",\"hash\":\"{Text(ledger)}\"}},"
                + $"{{\"store\":\"{Vault}\",\"hash\":\"{Text(vault)}\"}}]"));
        Assert.That(
            scenario.GetProperty("finalStateHash").GetString(),
            Is.EqualTo(Text(CombinedInOrder(NoEntities.Hash, ledger, vault))));
        Assert.That(run.ExitCode, Is.Zero);
    }

    [Test]
    public void Bench_AScenarioThatRunsAWorld_SaysItsFinalStateHashAndHowManyStoresItHad()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine, Scenario, new ScenarioBaseline(TickNanoseconds, TickNanoseconds, TickNanoseconds));
        using var world = new BankWorldScenario();

        var run = TestBench.Run(["bench", "test", "--baselines", path], clock => [world.Scenario(clock)]);

        Assert.That(run.Error, Is.Empty);

        // One bounded line however many stores a world has; the JSON above carries every one of them.
        var final = CombinedInOrder(
            NoEntities.Hash, HashOfATableWhoseFirstValueIs(TicksOfThePass), HashOfATableWhoseFirstValueIs(0));
        Assert.That(
            run.Output, Does.Contain($"        final state hash {Text(final)}, stores 3" + Environment.NewLine));
        Assert.That(run.ExitCode, Is.Zero);
    }

    [Test]
    public void BenchJson_AScenarioThatRunsNoWorld_CarriesNoStateHashes_AndTheTextReportSaysNothingOfThem()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(
            TestBench.Machine, "test:one", new ScenarioBaseline(50_000, 50_000, 50_000));

        var asJson = TestBench.Run(
            ["bench", "test", "--json", "--baselines", path],
            clock => [TestBench.FiftyMicrosecondTicks(clock, "test:one")]);
        var asText = TestBench.Run(
            ["bench", "test", "--baselines", path],
            clock => [TestBench.FiftyMicrosecondTicks(clock, "test:one")]);

        using var report = JsonDocument.Parse(asJson.Output);
        var scenario = report.RootElement.GetProperty("scenarios").EnumerateArray().Single();

        // The fields are there and empty, so a reader always finds them, as with what a scenario produced.
        Assert.That(scenario.GetProperty("finalStateHash").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(scenario.GetProperty("storeHashes").ValueKind, Is.EqualTo(JsonValueKind.Null));
        Assert.That(asText.Output, Does.Not.Contain("state hash"));
        Assert.That(asJson.ExitCode, Is.Zero);
    }

    private static string Text(ulong hash) => string.Create(CultureInfo.InvariantCulture, $"0x{hash:X16}");

    // The hash a store of the bank has when its first value is the one given and the rest are zero: of a
    // table built for the comparison, so no hash is copied into the test from the code it tests.
    private static ulong HashOfATableWhoseFirstValueIs(long value)
    {
        var table = new TableStore(new NamespacedId("x:fresh"), Rows, typeof(long));
        table.Write<long>(0)[0] = value;
        return table.Hash();
    }

    // xxHash3, by the package itself, of the hashes as eight little-endian bytes each, in the order given.
    private static ulong CombinedInOrder(params ReadOnlySpan<ulong> hashes)
    {
        var bytes = new byte[hashes.Length * sizeof(ulong)];
        for (var i = 0; i < hashes.Length; i++)
        {
            BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(i * sizeof(ulong)), hashes[i]);
        }

        return XxHash3.HashToUInt64(bytes);
    }

    /// <summary>
    /// A scenario whose tick is one tick of a world of two stores, declared through the public API of
    /// Economicon.Core and Economicon.Sim alone, as a mod's world scenario is.
    /// </summary>
    private sealed class BankWorldScenario : IDisposable
    {
        private MetricSampler? _metrics;
        private World? _world;

        public BenchmarkScenario Scenario(FakeClock clock) =>
            new(BenchStateHashesTests.Scenario, TestBench.WarmUpTicks, TestBench.MeasuredTicks, TestBench.Budget,
                _ => Start(clock))
            {
                StateHashes = () => WorldStateHashes.Of(_world!),
            };

        public void Dispose() => _metrics?.Dispose();

        private Action<long> Start(FakeClock clock)
        {
            var metrics = new MetricSampler(capacity: 8);
            var world = new WorldBuilder([new BankModule()])
            {
                Seed = new WorldSeed(1),
                Time = clock,
                Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
                Metrics = metrics,
                Profiler = new Profiler(clock, capacity: 8),

                // No system of this world splits its work: a scheduler of the calling thread alone makes no
                // thread, so nothing is left to dispose.
                Jobs = new JobScheduler(threadCount: 1),
                ChunkSize = 1,
                MaximumLiveEntityIds = 1,
                TimedTickCapacity = 1,
            }.Build();

            // A pass of its own for every start, as the engine's suite has: the sampler holds its meters
            // until it is disposed, so the pass before this one goes now.
            _metrics?.Dispose();
            _metrics = metrics;
            _world = world;

            return _ => world.Advance();
        }
    }

    // A vault nothing writes, registered before the ledger its one system writes every tick.
    private sealed class BankModule : IModule
    {
        public NamespacedId Id { get; } = new("test:bank");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
            builder.AddTableStore(new NamespacedId(Vault), Rows, typeof(long));
            var ledger = builder.AddTableStore(new NamespacedId(Ledger), Rows, typeof(long));
            builder.AddSystem(
                new SystemDeclaration(new NamespacedId("test:posting"), SystemPhase.Update, new PostingSystem(ledger))
                {
                    Writes = [ledger.Id],
                });
        }
    }

    private sealed class PostingSystem(TableStore ledger) : ISystem
    {
        public void Run(in SystemContext context) => ledger.Write<long>(0)[0] = context.Tick + 1;
    }
}
