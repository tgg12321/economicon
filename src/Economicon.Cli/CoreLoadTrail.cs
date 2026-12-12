// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using FileTrail = Economicon.Core.HashTrail;

namespace Economicon.Cli;

/// <summary>
/// The trail's <c>core-load</c> section: the hash of every store of one <c>core-load</c> world at the end of
/// every one of its ticks, which is what CI compares between Windows, Linux, macOS ARM64 and the native
/// build (goal.md, *Done when*, "Machines"). The load's visits, its fold in chunk order, its churn and its
/// hashing are the whole simulation tier running at once, so this section is the one that moves when any of
/// them comes out differently on a machine. Every line names its tick and its store, so the first line two
/// machines differ in says which tick and which store moved, and the lines come in tick order, so that line
/// is the earliest divergence and not only the first one listed.
/// </summary>
public static class CoreLoadTrail
{
    /// <summary>The section's name, under the engine's own pack.</summary>
    public const string SectionName = EngineTrail.Name + ":core-load";

    /// <summary>
    /// The entities the section's world holds. A tenth of the scenario's size: the comparison is about
    /// results and not speed, and this is the size the hosted equality proofs run at
    /// (<c>CoreLoadSize.FewestEntities</c>), still the bottom of the world sizes the engine is designed for
    /// (docs/design, section 1), still ten chunks of entities for each visit system to split, and a tenth of
    /// the fill ticks a new world takes (progress.md, T6).
    /// </summary>
    public const int Entities = 10_000;

    /// <summary>How many of them every tick removes, and how many it spawns in their place: the scenario's own.</summary>
    public const int ChurnPerTick = CoreLoadModule.ScenarioChurnPerTick;

    /// <summary>
    /// The rows of the table store the field pass writes and folds in chunk order: the hosted proofs' count,
    /// which is several chunks at the chunk size below, so the ordered reduction the trail compares is a
    /// reduction over more than one chunk.
    /// </summary>
    public const int FieldRows = 8_192;

    /// <summary>The elements a chunk of the world's parallel work holds: the scenario's own.</summary>
    public const int ChunkSize = CoreLoadModule.ScenarioChunkSize;

    /// <summary>
    /// The worker threads the section's world splits its chunks across. Two and not the machine's count:
    /// nothing about the trail may be read from the machine, or a run on a runner of two cores and one on a
    /// PC of sixteen would be comparing different runs. Two is what makes a chunk run beside another chunk,
    /// which one would not; that the count itself changes nothing is the thread sweep's own proof
    /// (CoreLoadThreadSweepTests), not this section's.
    /// </summary>
    public const int Threads = 2;

    /// <summary>The seed of the section's world.</summary>
    public const ulong Seed = 1;

    /// <summary>
    /// The ticks the section covers, each a line per store: more than the hundred the goal asks the
    /// comparison to cover, and far inside the time and size the whole trail is bound by (progress.md, T6).
    /// </summary>
    public const int Ticks = 128;

    // What a line carries where another section's carries the outcome of an operation. A store's hash cannot
    // fail, and the word keeps every line of the trail one shape, so the line a comparison stops at reads
    // like the lines around it.
    private const string Ok = "ok";

    private const long WorldId = 1;

    // Nothing of a tick's own numbers is read, so the world keeps the fewest ticks of system times and
    // metric samples it can be built with.
    private const int NothingIsMeasured = 1;

    /// <summary>
    /// The section, which advances its world and writes its lines when the trail is written and not before.
    /// </summary>
    /// <param name="ticks">
    /// The ticks to cover, <see cref="Ticks"/> for the trail CI compares. A test takes a prefix of the same
    /// world, which is the same ticks and a fraction of the time.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">Fewer than one tick.</exception>
    public static HashTrailSection Section(int ticks = Ticks)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ticks, 1);

        return new HashTrailSection(SectionName, trail => WriteTo(trail, ticks));
    }

    /// <summary>
    /// The load the section's world is built from: the scenario's shape at the section's own size, which a
    /// test reads back to show no number of it comes from the machine.
    /// </summary>
    public static CoreLoadModule TheSectionsLoad() => new(Entities, ChurnPerTick, FieldRows);

    /// <summary>
    /// Advances a world of <see cref="TheSectionsLoad"/> through its fill ticks and then
    /// <paramref name="ticks"/> ticks, writing every store's hash as each of those ticks closes.
    /// </summary>
    private static void WriteTo(FileTrail trail, int ticks)
    {
        var load = TheSectionsLoad();
        using var jobs = new JobScheduler(Threads);
        using var metrics = new MetricSampler(NothingIsMeasured);

        // The log before the stream it writes: its own thread ends once every line is in the stream.
        using var log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information);
        var world = new WorldBuilder([load])
        {
            Seed = new WorldSeed(Seed),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(TimeProvider.System, NothingIsMeasured, Threads),
            Jobs = jobs,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = load.Entities,
            StartingEntityRows = load.EntitiesPerArchetype,
            StartingEntityCommands = load.ChurnPerTick,
            TimedTickCapacity = NothingIsMeasured,

            // Every store hashed every tick, which is the load's own shape, and one hash tick held: each tick
            // is written out as it closes, so the world never carries the ticks already written.
            CheckpointInterval = 1,
            HashTickCapacity = 1,

            // The tick a comparison judges is the tick a game runs, which is the one the suite's own world
            // leaves the store-access check and the per-store hash out of (EngineSuite.cs). Every tick here
            // is a checkpoint, so the trail this writes is the same trail either way.
            ChecksStoreAccess = false,
            HashesEveryStoreEveryTick = false,
        }.Build();
        // Played and not stepped, as every world of this binary but a benchmark scenario's is: one player
        // slot over a loopback transport (principle 6). The section's lines are the world's own store
        // hashes, which playing a world rather than stepping it does not move - and that is what the
        // comparison between machines would show if it ever did.
        var session = OnePlayerSession.Over(world, commandLog: null);
        for (var fill = 0; fill < load.FillTicks; fill++)
        {
            OnePlayerSession.PlayOneTick(session);
        }

        for (var tick = 0; tick < ticks; tick++)
        {
            OnePlayerSession.PlayOneTick(session);
            WriteTheTicksHashes(trail, world.HashTrail);
        }
    }

    // The one hash tick the world holds: its stores in the trail's own order, which is their IDs' order.
    private static void WriteTheTicksHashes(FileTrail trail, Sim.HashTrail hashes)
    {
        for (var store = 0; store < hashes.StoreCount; store++)
        {
            var (tick, id, hash) = hashes[store];
            trail.Line(
                id.ToString(), tick.ToString(CultureInfo.InvariantCulture), Ok, TrailRow.Hex(hash));
        }
    }
}
