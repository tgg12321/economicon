// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using SampleBasePack;
using static System.FormattableString;
using FileTrail = Economicon.Core.HashTrail;

namespace Economicon.Cli;

/// <summary>
/// The trail's <c>pack-rules</c> section: the sample world ticked twice, once from the base pack alone and
/// once with every sample mod of it beside the binary over it, each as one line carrying the packs the load
/// held, the defs they came to and the state the world ended on (goal.md, *Done when*, "The same trail on
/// every operating system"). The rules a pack of files alone brings - a patched formula, a modifier over
/// every row, an effect under a condition - are evaluated by the simulation tier over fixed-point numbers,
/// so this is the section that moves when a machine reads those rules differently.
/// <para>
/// The two lines differ, and that is the section's other proof: a load with a data pack over the base pack
/// ends on another number than the base pack alone, so the trail CI compares carries the change the pack
/// made and not only the base game. The second load is every sample pack that depends on the base pack,
/// found beside the binary rather than named here, so no file of the engine names a mod (goal.md,
/// *Done when*, "A data mod changes the world").
/// </para>
/// </summary>
internal static class PackRulesTrail
{
    /// <summary>The section's name, under the engine's own pack.</summary>
    public const string SectionName = EngineTrail.Name + ":pack-rules";

    /// <summary>
    /// The ticks each of the two worlds is played for. The load's effects add to a stock every tick, so each
    /// tick carries every tick before it into the number the line ends on; sixteen of them over a world of a
    /// handful of rows cost a fraction of the trail's own time (progress.md, T8).
    /// </summary>
    public const int Ticks = 16;

    /// <summary>The seed of both worlds.</summary>
    public const ulong Seed = 1;

    // The worker threads both worlds split their chunks across. Two and not the machine's count: nothing
    // about the trail may be read from the machine (CoreLoadTrail.Threads).
    private const int Threads = 2;

    // The elements a chunk of the world's parallel work holds. The store the rules run over is a handful of
    // rows, so one chunk holds all of them whatever this is; it is named rather than read from anywhere so
    // that no number of the trail comes from the machine.
    private const int ChunkSize = 1_024;

    // What a line carries where another section's carries the outcome of an operation: a world's state hash
    // cannot fail, and the word keeps every line of the trail one shape (CoreLoadTrail).
    private const string Ok = "ok";

    private const long WorldId = 1;

    // Nothing of a tick's own numbers is read, so the worlds keep the fewest ticks of system times, metric
    // samples and hashes they can be built with.
    private const int NothingIsMeasured = 1;

    // The sample world spawns no entities: its rules run over a table store the pack's defs fill.
    private const int NoEntitiesAreSpawned = 1;

    // The name each load is written under, the first field of its line.
    private const string TheBasePackAlone = "base-pack";

    private const string TheBasePackAndTheModsOverIt = "base-pack-and-mods";

    /// <summary>
    /// Both lines' names, as the comparing job is given them: four trails that all lost this section are the
    /// same bytes as each other, so the job requires each line by name rather than trusting the comparison
    /// (<c>.github/compare-trails.ps1</c>, <c>-Required</c>).
    /// </summary>
    public const string RequiredLines =
        SectionName + " " + TheBasePackAlone + "," + SectionName + " " + TheBasePackAndTheModsOverIt;

    /// <summary>
    /// The section, which loads its packs and plays its worlds when the trail is written and not before.
    /// </summary>
    public static HashTrailSection Section() => new(SectionName, WriteTo);

    /// <summary>
    /// The sample mods of the base pack beside the binary, in one order on every machine: a data pack ships
    /// as files alone, so it is found where it was copied rather than named in code. A test holds that at
    /// least one is there, so a build that shipped none fails rather than writing the same line twice.
    /// </summary>
    /// <remarks>
    /// A pack that does not depend on the base pack is another game's base pack, which ships beside the
    /// binary as well and means nothing loaded over this one, so only the packs that name it count.
    /// </remarks>
    public static string[] ThePacksOverTheBasePack()
    {
        // Every sample pack is published under one folder, each in a folder of its own, each keeping its
        // files in a folder of the same name as the base pack's: so the base pack's own grandparent is where
        // to look and its own last part is what to look for in each sample.
        var samples = Path.GetDirectoryName(Path.GetDirectoryName(BasePack.Folder))!;
        var packFolder = Path.GetFileName(BasePack.Folder);

        return
        [
            .. Directory.EnumerateDirectories(samples)
                .Select(sample => Path.Combine(sample, packFolder))
                .Where(folder => Directory.Exists(folder)
                    && !string.Equals(folder, BasePack.Folder, StringComparison.Ordinal)
                    && DependsOnTheBasePack(folder))
                .Order(StringComparer.Ordinal),
        ];
    }

    /// <summary>
    /// Whether the pack in <paramref name="folder"/> names the base pack among its dependencies, read from
    /// the manifest it shipped with rather than from anything the engine holds about it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The pack beside the binary has no manifest to read.</exception>
    private static bool DependsOnTheBasePack(string folder)
    {
        var basePackId = ManifestOf(BasePack.Folder).Id;
        return ManifestOf(folder).Dependencies.Any(
            dependency => string.Equals(dependency.Id, basePackId, StringComparison.Ordinal));
    }

    private static PackManifest ManifestOf(string folder)
    {
        var file = Path.Combine(folder, PackManifest.FileName);
        var (manifest, error) = PackManifest.Read(folder, File.ReadAllBytes(file));
        return manifest ?? throw new InvalidOperationException(
            $"The pack beside the binary under '{folder}' has no manifest to read: {error}");
    }

    private static void WriteTo(FileTrail trail)
    {
        WriteTheWorldOf(trail, TheBasePackAlone, [BasePack.Folder]);
        WriteTheWorldOf(trail, TheBasePackAndTheModsOverIt, [BasePack.Folder, .. ThePacksOverTheBasePack()]);
    }

    /// <summary>
    /// Loads <paramref name="folders"/> as one content load, plays a sample world of it for
    /// <see cref="Ticks"/> ticks, and writes the one line that names the load and the state it ended on.
    /// </summary>
    /// <exception cref="InvalidOperationException">The packs did not load, so there is no world to play.</exception>
    private static void WriteTheWorldOf(FileTrail trail, string name, string[] folders)
    {
        // The engine's own def types beside the sample's: the base pack carries a world-settings def, which
        // the engine registers as any module registers a def type (EngineDefsModule).
        IModule[] modules = [new EngineDefsModule(), new SampleModule()];
        using var packs = PackSet.Open([.. folders]);
        var load = ContentLoad.Of(packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules));
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                $"The trail's own packs under '{string.Join("', '", folders)}' did not load: {load.Errors[0]}");
        }

        trail.Line(
            name,
            Invariant($"packs={folders.Length}"),
            Invariant($"defs={load.Defs.Length}"),
            Invariant($"ticks={Ticks}"),
            Ok,
            TrailRow.Hex(TheStateAfterTheTicks(load, modules)));
    }

    // The world the load comes to, played tick by tick as every world of this binary is - one player slot
    // over a loopback transport - and the hash its stores ended on.
    private static ulong TheStateAfterTheTicks(ContentLoad load, IModule[] modules)
    {
        using var jobs = new JobScheduler(Threads);
        using var metrics = new MetricSampler(NothingIsMeasured);

        // The log before the stream it writes: its own thread ends once every line is in the stream.
        using var log = new JsonLinesLog(Stream.Null, WorldId, LogLevel.Information);
        var world = new WorldBuilder(modules)
        {
            Seed = new WorldSeed(Seed),

            // A load that reported no fault has a database (ContentLoad.Database).
            Defs = load.Database!,
            Rules = load.Rules,
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Profiler = new Profiler(TimeProvider.System, NothingIsMeasured, Threads),
            Jobs = jobs,
            ChunkSize = ChunkSize,
            MaximumLiveEntityIds = NoEntitiesAreSpawned,
            TimedTickCapacity = NothingIsMeasured,

            // Every store hashed as each tick closes, and one hash tick held: the line carries the state the
            // last tick left, so the world never has to keep the ticks before it.
            CheckpointInterval = 1,
            HashTickCapacity = NothingIsMeasured,
        }.Build();
        var session = OnePlayerSession.Over(world, commandLog: null);
        for (var tick = 0; tick < Ticks; tick++)
        {
            OnePlayerSession.PlayOneTick(session);
        }

        return world.FinalStateHash();
    }
}
