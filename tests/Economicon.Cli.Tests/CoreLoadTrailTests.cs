// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using FileTrail = Economicon.Core.HashTrail;

namespace Economicon.Cli.Tests;

/// <summary>
/// The trail's <c>core-load</c> section: every store's hash at the end of every tick of one world of the
/// load, which is what CI compares between Windows, Linux, macOS and the native build (goal.md, *Done when*,
/// "Machines"). These read a prefix of the trail's own ticks - the same world, seed and size, advanced fewer
/// times - which the fast tier can afford; the whole section is written by the verb's own slow tests.
/// </summary>
public class CoreLoadTrailTests
{
    private const string Section = "engine:core-load";

    // A prefix of the trail's ticks: a world of the trail's size reaches every kind of change a later tick
    // makes - a visit, a fold, a removal and a spawn - in its first tick, so four of them read the section's
    // order, its tick numbers and its hashes without folding over all of them.
    private const int FewTicks = 4;

    // The fewest ticks the goal asks the comparison to cover.
    private const int TicksTheGoalAsksFor = 100;

    [Test]
    public void Section_OverAPrefixOfItsTicks_HoldsEveryStoresHashOfEveryTick_InTickThenStoreOrder()
    {
        var hashes = TheHashesOfAWorldAdvanced(FewTicks);

        var written = LinesOf(CoreLoadTrail.Section(FewTicks));

        Assert.That(written, Is.EqualTo(hashes).And.Not.Empty);
    }

    // The section's whole point: a line names the tick and the store it holds the hash of, so the first line
    // two machines differ in says which tick and which store moved.
    [Test]
    public void Section_OverAPrefixOfItsTicks_NamesTheTickAndTheStoreOnEveryLine()
    {
        var fields = LinesOf(CoreLoadTrail.Section(FewTicks)).Select(line => line.Split(' ')).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(
                fields.Select(line => line[2]).Distinct(StringComparer.Ordinal).ToArray(),
                Has.Length.EqualTo(FewTicks));
            Assert.That(
                fields.Select(line => line[1]).Distinct(StringComparer.Ordinal).ToArray(),
                Has.Length.EqualTo(fields.Length / FewTicks));
        });
    }

    // One machine's own two runs agreeing is what the comparison between four machines rests on.
    [Test]
    public void Section_WrittenTwiceInOneProcess_HoldsTheSameLines()
    {
        var first = LinesOf(CoreLoadTrail.Section(FewTicks));

        var second = LinesOf(CoreLoadTrail.Section(FewTicks));

        Assert.That(second, Is.EqualTo(first).And.Not.Empty);
    }

    // The trail's world is the one input that decides what the comparison covers, and none of it is read from
    // the machine: the counts are the section's own, and the ticks are at least the number the goal asks for.
    [Test]
    public void Trail_TheWorldItsCoreLoadSectionAdvances_IsTheSizeTicksAndSeedTheSectionNames()
    {
        var load = CoreLoadTrail.TheSectionsLoad();

        Assert.Multiple(() =>
        {
            Assert.That(CoreLoadTrail.Ticks, Is.GreaterThanOrEqualTo(TicksTheGoalAsksFor));
            Assert.That(
                (load.Entities, load.ChurnPerTick, load.FieldRows),
                Is.EqualTo((CoreLoadTrail.Entities, CoreLoadTrail.ChurnPerTick, CoreLoadTrail.FieldRows)));
            Assert.That(load.FillTicks, Is.EqualTo(CoreLoadTrail.Entities / CoreLoadTrail.ChurnPerTick));
            Assert.That(CoreLoadTrail.ChunkSize, Is.GreaterThan(0));
            Assert.That(CoreLoadTrail.Threads, Is.GreaterThan(1));
        });
    }

    /// <summary>
    /// The lines the section's own world writes, worked out here: a world of the section's load, seed and
    /// chunk size, filled and then advanced <paramref name="ticks"/> times, keeping every one of those ticks
    /// in its own hash trail, read back in the trail's order.
    /// </summary>
    private static string[] TheHashesOfAWorldAdvanced(int ticks)
    {
        var load = CoreLoadTrail.TheSectionsLoad();
        using var jobs = new JobScheduler(CoreLoadTrail.Threads);
        using var metrics = new MetricSampler(capacity: 4);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var world = new WorldBuilder([load])
        {
            Seed = new WorldSeed(CoreLoadTrail.Seed),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 4, CoreLoadTrail.Threads),
            Jobs = jobs,
            ChunkSize = CoreLoadTrail.ChunkSize,
            MaximumLiveEntityIds = load.Entities,
            StartingEntityRows = load.EntitiesPerArchetype,
            StartingEntityCommands = load.ChurnPerTick,
            TimedTickCapacity = 1,
            CheckpointInterval = 1,

            // Every tick the lines cover kept at once, so the hashes are read from the world's own trail in
            // its own order rather than one tick at a time.
            HashTickCapacity = ticks,
            ChecksStoreAccess = false,
        }.Build();
        for (var fill = 0; fill < load.FillTicks + ticks; fill++)
        {
            world.Advance();
        }

        var trail = world.HashTrail;
        var lines = new string[ticks * trail.StoreCount];
        for (var entry = 0; entry < lines.Length; entry++)
        {
            var (tick, store, hash) = trail[trail.Count - lines.Length + entry];
            lines[entry] = FormattableString.Invariant(
                $"{Section} {store} {tick.ToString(CultureInfo.InvariantCulture)} ok {TrailRow.Hex(hash)}");
        }

        return lines;
    }

    private static string[] LinesOf(HashTrailSection section)
    {
        using var output = new MemoryStream();
        FileTrail.Write(output, section);

        return Encoding.UTF8.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }
}
