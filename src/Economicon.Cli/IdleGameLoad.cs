// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using IdleGame;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The world behind the idle game's bench scenarios: the game's own pack with a pack of this load's own over
/// it that opens the game at the crowd it is handed, which is one of the two sizes the game's budgets are
/// promises about (<see cref="IdleGameCrowd"/>). Built and founded in the scenario's start, which is not
/// timed, so every measured tick is a tick of the standing game.
/// </summary>
internal sealed class IdleGameLoad : IDisposable
{
    // The chunk size every scenario of the engine's that splits its work is measured at
    // (CoreLoadModule.ScenarioChunkSize), so the idle game's tick is read beside them.
    public const int ChunkSize = CoreLoadModule.ScenarioChunkSize;

    // The folder this load keeps its generated pack in, under the machine's temporary folder: the prefix
    // every folder it may write or remove starts with (BenchPackFixture). Each crowd gets a folder of its
    // own under it, named for its pack.
    private const string FolderPrefix = "economicon-bench-idle-game";

    // Any version of the game, as every generated bench pack's manifest says.
    private const string EveryGameVersion = "(,)";

    // No byte-order mark and line feeds throughout, so the pack is the same bytes on every machine and a
    // folder already holding it is left alone (BenchPackFixture).
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly MemoryStream _written = new();
    private readonly JsonLinesLog _log;
    private readonly MetricSampler _metrics;

    /// <summary>
    /// Writes the load's pack where it is not already on the disk, loads the game's content with it, builds
    /// the world and founds its workshops.
    /// </summary>
    /// <param name="time">The host's clock, the only one a scenario may read.</param>
    /// <param name="jobs">The pool the game's tick hands its chunks to.</param>
    /// <param name="threadCount">How many threads of that pool a tick splits its workshops over.</param>
    /// <param name="zoneCapacity">How many profiler zones the world's ring holds before it wraps.</param>
    /// <param name="timedTickCapacity">How many ticks of the systems' times the world keeps, at least one.</param>
    /// <param name="crowd">How many workshops of each kind the load's pack opens the game with.</param>
    /// <exception cref="InvalidOperationException">The packs did not load, so there is no world to tick.</exception>
    public IdleGameLoad(
        TimeProvider time,
        JobScheduler jobs,
        int threadCount,
        int zoneCapacity,
        int timedTickCapacity,
        IdleGameCrowd crowd)
    {
        Crowd = crowd;
        var folder = PackFolderOf(crowd);
        IModule[] modules = [new IdleModule()];
        using var packs = PackSet.Open([IdlePack.Folder, folder]);
        var content = ContentLoad.Of(packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules));
        if (!content.Ok)
        {
            throw new InvalidOperationException(
                $"The idle game's pack and the benchmark's own under '{folder}' did not load: "
                    + content.Errors[0]);
        }

        // The log's lines go to a buffer this load owns rather than to Stream.Null, as the game's own tests
        // do: nothing of the game writes a line a tick, so what it costs is the log context alone.
        _log = new JsonLinesLog(_written, world: 1, LogLevel.Information);
        _metrics = new MetricSampler(capacity: 8);
        World = new WorldBuilder(modules)
        {
            // Nothing the measured ticks do draws, so any seed does; a fixed one keeps a pass the same from
            // one run to the next, as the engine suite's scenarios are measured with.
            Seed = new WorldSeed(20_261_222),
            Time = time,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(time, zoneCapacity, threadCount),
            Jobs = jobs,
            Defs = content.Database!,
            Rules = content.Rules,
            ChunkSize = ChunkSize,

            // Workshops are the only entities the game spawns, so the world holds exactly the crowd's own,
            // and the founding tick spawns all of them at once.
            MaximumLiveEntityIds = crowd.Workshops,
            StartingEntityRows = crowd.Workshops,
            StartingEntityCommands = crowd.Workshops,
            TimedTickCapacity = timedTickCapacity,

            // A pass measures the tick players get: neither the store-access check nor the every-tick
            // hashing a development run has (EngineSuite).
            ChecksStoreAccess = false,
            HashesEveryStoreEveryTick = false,
        }.Build();

        // The founding tick, which stands every workshop the pack opened the game with: the world's setup
        // and no tick a pass measures, as the core-load family's fill ticks are.
        World.Advance();
    }

    /// <summary>The game's world, whose ticks the pass measures.</summary>
    public World World { get; }

    /// <summary>The crowd this load opened the game at.</summary>
    public IdleGameCrowd Crowd { get; }

    /// <summary>How many workshops stand in the world, summed over every kind the content holds.</summary>
    public long Standing
    {
        get
        {
            var kinds = (TableStore)World.GetStore(IdleModule.Kinds);
            var owned = kinds.Read<long>(IdleModule.WorkshopsOwned);
            var standing = 0L;
            for (var kind = 0; kind < owned.Length; kind++)
            {
                standing += owned[kind];
            }

            return standing;
        }
    }

    /// <summary>
    /// How many units of goods the run's workshops have made in all: a number that rises every tick a
    /// workshop finishes a run, so what the report carries says which ticks really ran.
    /// </summary>
    public long Made
    {
        get
        {
            var stock = (TableStore)World.GetStore(IdleModule.Stock);
            var made = stock.Read<long>(IdleModule.StockMade);
            var total = 0L;
            for (var good = 0; good < made.Length; good++)
            {
                total += made[good];
            }

            return total;
        }
    }

    /// <summary>
    /// Writes the pack that opens the game at <paramref name="crowd"/> where it is not already on the disk,
    /// and answers with the folder it is in. Public to this binary because the game's drawn scene loads the
    /// same pack over the game's own packs, exactly where a mod of a player's would load
    /// (<see cref="IdleGameFrameLoad"/>).
    /// </summary>
    public static string PackFolderOf(IdleGameCrowd crowd)
    {
        var (folder, _) = BenchPackFixture.Written(
            Path.Combine(Path.GetTempPath(), FolderPrefix, crowd.PackId), FolderPrefix, Files(crowd));
        return folder;
    }

    /// <summary>Advances the game one tick: the work a measured tick of the scenario is.</summary>
    public void RunTick() => World.Advance();

    public void Dispose()
    {
        _metrics.Dispose();
        _log.Dispose();
        _written.Dispose();
    }

    // The pack's files: a manifest and the one def file, written by hand rather than serialized, as every
    // other generated bench pack's are, so the bytes are fixed and the def file reads as the file a modder
    // writes.
    private static ImmutableArray<(string Path, byte[] Bytes)> Files(IdleGameCrowd crowd) =>
    [
        (PackManifest.FileName, Utf8.GetBytes(
            $"{{\n  \"id\": \"{crowd.PackId}\",\n  \"version\": \"1.0.0\",\n"
                + $"  \"gameVersions\": \"{EveryGameVersion}\",\n  \"dependencies\": [\"idle\"]\n}}\n")),
        (Path.Combine("defs", "crowd.json"), Utf8.GetBytes(CrowdFile(crowd))),
    ];

    // The one def file: each workshop kind of the base pack patched to open the game at its share of the
    // crowd, and capped there, so nothing can be bought on top of them and every tick of a pass works the
    // same crowd. The shares are the game's own chain - more digsites than pressworks, more pressworks than
    // toolworks - and the very numbers the game's own tests measure those sizes at
    // (tests/IdleGame.Tests/packs/crowd and packs/many).
    private static string CrowdFile(IdleGameCrowd crowd) =>
        FormattableString.Invariant(
            $$"""
            [
              {
                "type": "idle:workshop-kind",
                "id": "idle:digsite",
                "patch": { "startingCount": {{crowd.Digsites}}, "mostOwned": {{crowd.Digsites}} }
              },
              {
                "type": "idle:workshop-kind",
                "id": "idle:pressworks",
                "patch": { "startingCount": {{crowd.Pressworks}}, "mostOwned": {{crowd.Pressworks}} }
              },
              {
                "type": "idle:workshop-kind",
                "id": "idle:toolworks",
                "patch": { "startingCount": {{crowd.Toolworks}}, "mostOwned": {{crowd.Toolworks}} }
              }
            ]

            """).ReplaceLineEndings("\n");
}
