// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Cli;

/// <summary>
/// The two defs databases the save-remap scenario saves and loads over
/// (<see cref="EngineSuite.SaveRemapName"/>): the bench pack <c>content-read</c> reads, for the 20,000 defs a
/// game's own content is the size of, loaded on its own for the run the save is written by, and loaded beside
/// one small pack of this load's own for the run that reads the save back. That pack's ID sorts before the
/// bench pack's, so the load order puts its one def first and every one of the bench pack's 20,000 defs comes
/// out on a dense ID one higher than the save was written with - a changed pack list, which is what the remap
/// stage is there for (goal.md, <c>Dense IDs move</c>).
///
/// Both are loaded in the scenario's start, which is not timed, and handed to the worlds as they are built, so
/// what a tick measures is a load of a save and never a load of content.
/// </summary>
internal sealed class SaveRemapContent
{
    /// <summary>How many content references the scenario's world holds (goal.md, <c>Performance</c>).</summary>
    public const int References = 100_000;

    // The pack the one nudging def belongs to. Ordinally before "contentread", which is the whole point: pack
    // load order breaks its ties by pack ID (PackOrder), and a pack that loads first shifts every slot after
    // it (DefSlots).
    private const string PackId = "benchremap";
    private const string NudgeDefId = $"{PackId}:nudge";

    // The load's own folder under the machine's temporary folder: the prefix every folder it may write or
    // remove starts with (BenchPackFixture).
    private const string FolderPrefix = "economicon-bench-save-remap";

    // Any version of the game, as the bench pack's manifest says: a pack the running version ruled out would
    // be a fault rather than a measurement.
    private const string EveryGameVersion = "(,)";

    // No byte-order mark and line feeds throughout, so the pack is the same bytes everywhere and the bytes on
    // the disk can be compared with the bytes this load would write (ContentReadPack).
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Writes the nudging pack where it is not already on the disk and loads both databases, each through the
    /// one call a game makes to load its content.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The packs did not load, or loaded without a database, so there are no defs to build a world from; or
    /// the two loads gave the bench pack's defs the same dense IDs, so there would be nothing to remap.
    /// </exception>
    public SaveRemapContent()
    {
        var bench = new ContentReadLoad();
        var (folder, _) = BenchPackFixture.Written(
            Path.Combine(Path.GetTempPath(), FolderPrefix), FolderPrefix, Files());
        Folder = folder;
        SavedSources = bench.Sources;
        LoadingSources = [.. bench.Sources, folder];
        Saved = Load(SavedSources);
        SavedReferences = TheReferencesUnder(Saved);
        Loading = Load(LoadingSources);
        LoadingReferences = TheReferencesUnder(Loading);

        // The fixture is worth nothing if the pack list it changes leaves the numbering where it was: a pass
        // over equal numbering would measure a remap that found nothing to do (ContentRemap.NeededFor answers
        // none) and report that as the budget's cost.
        if (SavedReferences[0] == LoadingReferences[0])
        {
            throw new InvalidOperationException(
                $"The two content loads of '{bench.Folder}', one of them beside '{folder}', gave the first "
                    + "bench def the same dense ID, so a load of one over the other would remap nothing.");
        }
    }

    /// <summary>Where the nudging pack is kept, named in the message a load that faulted throws.</summary>
    public string Folder { get; }

    /// <summary>The packs the run that writes the save loads: the bench pack alone.</summary>
    public ImmutableArray<string> SavedSources { get; }

    /// <summary>The packs the run that reads the save back loads: the bench pack and this load's own.</summary>
    public ImmutableArray<string> LoadingSources { get; }

    /// <summary>
    /// The defs the run that writes the save is built on. The save carries this run's numbering, because a
    /// snapshot writes the content table of the world it is of, so this is the database the save has to be
    /// written over for a load of it to have anything to remap.
    /// </summary>
    public DefDatabase Saved { get; }

    /// <summary>The defs the run that reads the save back is built on, where every bench def has moved.</summary>
    public DefDatabase Loading { get; }

    /// <summary>
    /// The reference to each of the bench pack's defs as the saving run numbered them, looked up once by
    /// name: a fill or a check of 100,000 references is then an array read apiece and never a name.
    /// </summary>
    public ImmutableArray<ContentRef> SavedReferences { get; }

    /// <summary>The reference to each of the bench pack's defs under <see cref="Loading"/>.</summary>
    public ImmutableArray<ContentRef> LoadingReferences { get; }

    /// <summary>
    /// Writes every row of the store's one column with the reference that row names, under the numbering
    /// <paramref name="references"/> came from. The rows cycle over the bench pack's 20,000 defs, five times
    /// over, so the references a load remaps are spread over the whole database rather than over one def.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is none.</exception>
    public static void FillTheReferences(TableStore store, ImmutableArray<ContentRef> references)
    {
        ArgumentNullException.ThrowIfNull(store);
        var column = store.Write<ContentRef>(0);
        for (var reference = 0; reference < column.Length; reference++)
        {
            column[reference] = references[reference % references.Length];
        }
    }

    /// <summary>
    /// How many of the store's references are not the reference that row names under
    /// <paramref name="references"/>: zero where a load put every one of them on this run's numbering.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="store"/> is none.</exception>
    public static long ReferencesNotOn(TableStore store, ImmutableArray<ContentRef> references)
    {
        ArgumentNullException.ThrowIfNull(store);
        var column = store.Read<ContentRef>(0);
        var wrong = 0L;
        for (var reference = 0; reference < column.Length; reference++)
        {
            if (column[reference] != references[reference % references.Length])
            {
                wrong++;
            }
        }

        return wrong;
    }

    // The reference to each of the bench pack's defs, in the order the pack writes them: type by type, and
    // inside a type by the def's place in its file (ContentReadPack.DefId).
    private static ImmutableArray<ContentRef> TheReferencesUnder(DefDatabase defs)
    {
        var references = ImmutableArray.CreateBuilder<ContentRef>(ContentReadLoad.Defs);
        for (var def = 0; def < ContentReadLoad.Defs; def++)
        {
            var id = new NamespacedId(ContentReadPack.DefId(
                def / ContentReadLoad.DefsPerType, def % ContentReadLoad.DefsPerType));
            if (!defs.TryGetSlot(id, out var slot))
            {
                throw new InvalidOperationException(
                    $"The content the benchmark loaded holds no def '{id}', which the save-remap world's "
                        + "references name.");
            }

            references.Add(ContentRef.Of(slot));
        }

        return references.MoveToImmutable();
    }

    private static DefDatabase Load(ImmutableArray<string> sources)
    {
        using var packs = PackSet.Open(sources);
        var load = ContentLoad.Of(
            packs,
            ModuleDefTypes.Of(new EngineDefsModule(), new ContentReadModule()),
            new RuleValueCatalogue([]));
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                $"The benchmark's own packs under '{string.Join("', '", sources)}' did not load: "
                    + $"{load.Errors[0]}");
        }

        // A load that reported no fault has a database (ContentLoad.Database).
        return load.Database!;
    }

    // The pack's files: a manifest and the one def file. Written by hand rather than serialized, as the bench
    // pack's are, so the bytes are fixed and the def file reads as the file a modder writes. It declares no
    // dependency on the bench pack, which is what leaves it first in load order; its reference to a def of a
    // pack it does not depend on still resolves, because the slots of the whole load are known before any def
    // is read (ContentRefJsonConverter).
    private static ImmutableArray<(string Path, byte[] Bytes)> Files() =>
    [
        (PackManifest.FileName, Utf8.GetBytes(
            $"{{\n  \"id\": \"{PackId}\",\n  \"version\": \"1.0.0\",\n"
                + $"  \"gameVersions\": \"{EveryGameVersion}\"\n}}\n")),
        (Path.Combine("defs", "nudge.json"), Utf8.GetBytes(Nudge())),
    ];

    // The one def: a def of the bench pack's own first type, so the pack brings no def type with it and the
    // only thing it changes about the load is how many defs come before the bench pack's.
    private static string Nudge() =>
        FormattableString.Invariant(
            $$"""
            [
              {
                "type": "{{ContentReadPack.TypeId(0)}}",
                "id": "{{NudgeDefId}}",
                "count": 1,
                "rate": 1.0000,
                "enabled": true,
                "label": "nudge",
                "needs": "{{ContentReadPack.DefId(0, 0)}}",
                "partOf": "{{ContentReadPack.DefId(0, 1)}}",
                "steps": [1],
                "labels": ["nudge"],
                "measure": { "weight": 1.0000, "limit": 1 }
              }
            ]

            """).ReplaceLineEndings("\n");
}
