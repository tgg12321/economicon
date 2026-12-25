// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The benchmark fixture the heaviest-world presentation scene runs beside <c>core-load</c>: it makes one
/// tick in so many last at least a stated length, and publishes a column of the world for a view to draw
/// (work/m4-frame-bench/goal.md, <c>Heaviest tick</c>). A world of a thousand entities here, where the scene
/// runs a hundred thousand: the cadence, the length and the publication are the same at any size.
/// </summary>
public class HeavyTicksTests
{
    private const int Entities = 1_000;
    private const int ChurnPerTick = 100;
    private const int FieldRows = 64;
    private const int HeavyEveryTicks = 4;
    private const int ChunkSize = 64;

    private JobScheduler _jobs = null!;
    private MetricSampler _metrics = null!;
    private JsonLinesLog _log = null!;
    private HeavyTicks _heavy = null!;

    [SetUp]
    public void MakeWhatAWorldNeeds()
    {
        _jobs = new JobScheduler(threadCount: 1);
        _metrics = new MetricSampler(capacity: 8);
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
    }

    [TearDown]
    public void ReleaseWhatAWorldNeeded()
    {
        _heavy?.Dispose();
        _log.Dispose();
        _metrics.Dispose();
        _jobs.Dispose();
    }

    /// <summary>
    /// One tick in every <see cref="HeavyEveryTicks"/> lasts at least the length the fixture was given, and
    /// the fixture keeps the tick it fell on and how long it really took, which is what the report lists. A
    /// cadence read off the wrong number, a wait that returned before its length, or a hold that began
    /// before the cadence was started, shows here.
    /// </summary>
    [Test]
    public void Run_TheHeavyTicks_LastAtLeastTheirLengthAndKeepWhatTheyObserved()
    {
        var length = TimeSpan.FromMilliseconds(20);
        var world = AWorldWithHeavyTicks(length, out var beforeTheWindow);

        AdvanceTwoCadences(world);

        var observed = _heavy.Observed(beforeTheWindow);
        Assert.Multiple(() =>
        {
            // The world's ten fill ticks fall on the cadence twice over, and none of them was held: a
            // fixture that held before the cadence started would hold up a host's setup, and with a long
            // enough hold would never let it finish.
            Assert.That(beforeTheWindow, Is.Zero);
            Assert.That(observed, Has.Count.EqualTo(2));
            Assert.That(observed.Select(tick => tick.Tick % HeavyEveryTicks), Is.All.Zero);
            Assert.That(observed.Select(tick => tick.Duration), Is.All.GreaterThanOrEqualTo(length));
            Assert.That(_heavy.HeavyTicksStarted - beforeTheWindow, Is.EqualTo(2));
        });
    }

    // Every other tick runs as it would without the fixture: a cadence that made every tick heavy would make
    // this world's eight ticks eight heavy ones.
    [Test]
    public void Run_TheTicksBetweenTheHeavyOnes_AreNoneOfThem()
    {
        var world = AWorldWithHeavyTicks(TimeSpan.FromMilliseconds(20), out var beforeTheWindow);

        AdvanceTwoCadences(world);

        Assert.That(_heavy.Observed(beforeTheWindow), Has.Count.LessThan(HeavyEveryTicks * 2));
    }

    /// <summary>
    /// The column the fixture publishes reaches its reader with the tick it was copied on, and a tick that
    /// changed the world's total changes the rows the reader takes: a view that drew a static fixture beside
    /// a running world would read the same row for ever (goal.md, <c>frame-load</c>).
    /// </summary>
    [Test]
    public void Register_ThePublishedColumn_HandsEachTicksOwnRowsToItsReader()
    {
        var buffer = new PublicationHandover<long>(PublicationHandover<long>.MinimumBufferCount, rowCapacity: 1);
        var world = AWorldWithHeavyTicks(TimeSpan.Zero, out _);
        world.Subscribe(_heavy.Id, new Publication<long>(buffer, _heavy));

        world.Advance();
        var first = TotalPublished(buffer, out var firstTick);
        world.Advance();
        var second = TotalPublished(buffer, out var secondTick);

        Assert.Multiple(() =>
        {
            Assert.That(firstTick, Is.EqualTo(world.Tick - 2));
            Assert.That(secondTick, Is.EqualTo(world.Tick - 1));
            Assert.That(second, Is.Not.EqualTo(first));
        });
    }

    private static long TotalPublished(PublicationHandover<long> buffer, out long tick)
    {
        Assert.That(buffer.TryTake(out var published), Is.True);
        tick = published.Tick;
        var total = published.Rows[0];
        buffer.Release();
        return total;
    }

    // Two whole cadences of the fixture, which hold two heavy ticks wherever the world's own tick count starts.
    private static void AdvanceTwoCadences(World world)
    {
        for (var tick = 0; tick < HeavyEveryTicks * 2; tick++)
        {
            world.Advance();
        }
    }

    // The world the fixture runs in, filled to size as the scene's is. The fill's own ticks fall on the
    // cadence too, so the heavy ticks it took are counted out: what a window reports is the heavy ticks of
    // that window.
    private World AWorldWithHeavyTicks(TimeSpan length, out int beforeTheWindow)
    {
        var core = new CoreLoadModule(Entities, ChurnPerTick, FieldRows);
        _heavy = new HeavyTicks(core.Id, CoreLoadModule.TotalId, publishedColumn: 0, HeavyEveryTicks, length);
        var world = new WorldBuilder([core, _heavy])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 8),
            Jobs = _jobs,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = Entities,
            StartingEntityRows = Entities / CoreLoadModule.Archetypes,
            StartingEntityCommands = ChurnPerTick,
            TimedTickCapacity = 1,
            HashTickCapacity = 1,
        }.Build();
        for (var fill = 0; fill < core.FillTicks; fill++)
        {
            world.Advance();
        }

        // As a host does once the world is filled and playing: the fill's own ticks are setup, and holding
        // one of them would hold up the setup rather than a frame (HeavyTicks.StartHoldingTicks).
        _heavy.StartHoldingTicks();
        beforeTheWindow = _heavy.HeavyTicksFinished;
        return world;
    }
}
