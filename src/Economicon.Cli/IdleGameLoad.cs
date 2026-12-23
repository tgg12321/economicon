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
/// The world behind <c>idle:game-load</c>: the idle game's own pack with a pack of this load's own over it
/// that opens the game at a hundred thousand workshops, the size the goal measures a tick at
/// (work/m7-idle-rules/goal.md, *Performance*). Built and founded in the scenario's start, which is not
/// timed, so every measured tick is a tick of the standing game.
/// </summary>
internal sealed class IdleGameLoad : IDisposable
{
    /// <summary>How many workshops of each kind the load's pack opens the game with, and the sum of them.</summary>
    public const int Digsites = 50_000;
    public const int Pressworks = 30_000;
    public const int Toolworks = 20_000;
    public const int Workshops = Digsites + Pressworks + Toolworks;

    // The chunk size every scenario of the engine's that splits its work is measured at
    // (CoreLoadModule.ScenarioChunkSize), so the idle game's tick is read beside them.
    public const int ChunkSize = CoreLoadModule.ScenarioChunkSize;

    // The pack this load writes, and the folder it keeps it in under the machine's temporary folder: the
    // prefix every folder it may write or remove starts with (BenchPackFixture).
    private const string PackId = "idlegamebench";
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
    /// <exception cref="InvalidOperationException">The packs did not load, so there is no world to tick.</exception>
    public IdleGameLoad(
        TimeProvider time, JobScheduler jobs, int threadCount, int zoneCapacity, int measuredTicks)
    {
        var (folder, _) = BenchPackFixture.Written(
            Path.Combine(Path.GetTempPath(), FolderPrefix), FolderPrefix, Files());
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

            // Workshops are the only entities the game spawns, so the world holds exactly the hundred
            // thousand of them, and the founding tick spawns all of them at once.
            MaximumLiveEntityIds = Workshops,
            StartingEntityRows = Workshops,
            StartingEntityCommands = Workshops,
            TimedTickCapacity = measuredTicks,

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
    private static ImmutableArray<(string Path, byte[] Bytes)> Files() =>
    [
        (PackManifest.FileName, Utf8.GetBytes(
            $"{{\n  \"id\": \"{PackId}\",\n  \"version\": \"1.0.0\",\n"
                + $"  \"gameVersions\": \"{EveryGameVersion}\",\n  \"dependencies\": [\"idle\"]\n}}\n")),
        (Path.Combine("defs", "crowd.json"), Utf8.GetBytes(Crowd())),
    ];

    // The one def file: each workshop kind of the base pack patched to open the game at its share of the
    // hundred thousand, and capped there, so nothing can be bought on top of them and every tick of a pass
    // works the same crowd. The shares are the game's own chain - more digsites than pressworks, more
    // pressworks than toolworks - and the very numbers the slow allocation test measures a tick at
    // (tests/IdleGame.Tests/packs/crowd).
    private static string Crowd() =>
        FormattableString.Invariant(
            $$"""
            [
              {
                "type": "idle:workshop-kind",
                "id": "idle:digsite",
                "patch": { "startingCount": {{Digsites}}, "mostOwned": {{Digsites}} }
              },
              {
                "type": "idle:workshop-kind",
                "id": "idle:pressworks",
                "patch": { "startingCount": {{Pressworks}}, "mostOwned": {{Pressworks}} }
              },
              {
                "type": "idle:workshop-kind",
                "id": "idle:toolworks",
                "patch": { "startingCount": {{Toolworks}}, "mostOwned": {{Toolworks}} }
              }
            ]

            """).ReplaceLineEndings("\n");
}
