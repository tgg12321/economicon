// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text;
using Economicon.Content;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The one defs database the many-worlds content scenario builds its eight worlds from
/// (<see cref="EngineSuite.CoreLoadWorldsFromContent"/>): the bench pack <c>content-read</c> reads, for the
/// 20,000 defs a game's own content is the size of, and a small pack of this load's own that adds the one
/// <c>engine:world-settings</c> def the worlds read their numbers out of. Loaded once in the scenario's
/// start, which is not timed, and handed to all eight worlds, so what a tick measures is worlds that share a
/// database and never a load.
///
/// The settings the pack carries are the very numbers the load builds a world with
/// (<see cref="CoreLoadWorlds"/>), so the worlds reading them out of content do the work the worlds reading
/// them from the host do, and the two variants' times and state can be read against each other.
/// </summary>
internal sealed class CoreLoadWorldsContent
{
    // The pack the settings def belongs to, and the def's own ID: a pack of this load's own, so the bench
    // pack it is loaded beside stays the pack content-read's budget was measured on.
    private const string PackId = "coreloadworlds";
    private const string SettingsDefId = $"{PackId}:world";

    // The load's own folder under the machine's temporary folder: the prefix every folder it may write or
    // remove starts with (BenchPackFixture).
    private const string FolderPrefix = "economicon-bench-core-load-worlds-content";

    // Any version of the game, as the bench pack's manifest says: a pack the running version ruled out would
    // be a fault rather than a measurement.
    private const string EveryGameVersion = "(,)";

    // No byte-order mark and line feeds throughout, so the pack is the same bytes everywhere and the bytes on
    // the disk can be compared with the bytes this load would write (ContentReadPack).
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Writes the settings pack where it is not already on the disk and loads it beside the bench pack,
    /// through the one call a game makes to load its content.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The packs did not load, or loaded without a database, so there are no defs to build a world from.
    /// </exception>
    public CoreLoadWorldsContent()
    {
        var bench = new ContentReadLoad();
        var (folder, _) = BenchPackFixture.Written(
            Path.Combine(Path.GetTempPath(), FolderPrefix), FolderPrefix, Files());
        Folder = folder;
        Sources = [.. bench.Sources, folder];

        using var packs = PackSet.Open(Sources);
        var load = ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new EngineDefsModule(), new ContentReadModule()),
            new RuleValueCatalogue([]));
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                $"The benchmark's own packs under '{bench.Folder}' and '{folder}' did not load: "
                    + $"{load.Errors[0]}");
        }

        // A load that reported no fault has a database (ContentLoad.Database).
        Defs = load.Database!;
    }

    /// <summary>Where the settings pack is kept, named in the message a load that faulted throws.</summary>
    public string Folder { get; }

    /// <summary>The packs the database was loaded from: the bench pack, then this load's own.</summary>
    public ImmutableArray<string> Sources { get; }

    /// <summary>The defs the two packs came to, the one database every world of the scenario is built on.</summary>
    public DefDatabase Defs { get; }

    // The pack's files: a manifest and the one def file. Written by hand rather than serialized, as the
    // bench pack's are, so the bytes are fixed and the def file reads as the file a modder writes.
    private static ImmutableArray<(string Path, byte[] Bytes)> Files() =>
    [
        (PackManifest.FileName, Utf8.GetBytes(
            $"{{\n  \"id\": \"{PackId}\",\n  \"version\": \"1.0.0\",\n"
                + $"  \"gameVersions\": \"{EveryGameVersion}\"\n}}\n")),
        (Path.Combine("defs", "world.json"), Utf8.GetBytes(WorldSettings())),
    ];

    // The one def: the engine's own world settings, at the numbers CoreLoadWorlds builds a world with.
    private static string WorldSettings() =>
        FormattableString.Invariant(
            $$"""
            [
              {
                "type": "{{EngineDefsModule.WorldSettingsType}}",
                "id": "{{SettingsDefId}}",
                "chunkSize": {{CoreLoadModule.ScenarioChunkSize}},
                "storeHashInterval": {{CoreLoadWorlds.WorldStoreHashInterval}},
                "commandCapacity": {{CoreLoadWorlds.WorldCommandCapacity}},
                "commandPayloadByteCapacity": {{CoreLoadWorlds.WorldCommandPayloadByteCapacity}},
                "commandPayloadByteLimit": {{CoreLoadWorlds.WorldCommandPayloadByteLimit}},
                "eventCapacity": {{CoreLoadWorlds.WorldEventCapacity}}
              }
            ]

            """).ReplaceLineEndings("\n");
}
