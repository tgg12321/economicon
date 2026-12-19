// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Sim.Tests;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What the snapshot diff makes of content two states numbered for themselves
/// (work/m3-save-pack-changes/goal.md, "Diff by content name"): a reference stands for the
/// <c>pack:name</c> its own state was saved under, so two states hold the same content wherever their
/// saved ID tables name it the same, whatever number either run gave it.
/// </summary>
public class SampleDataModSnapshotDiffTests
{
    private const int Rows = 3;

    /// <summary>The row of the stock store the tests put a thing in.</summary>
    private const int StockedRow = 1;

    /// <summary>The row they put a reference no ID table names in.</summary>
    private const int StrayRow = 2;

    /// <summary>The column of the stock store the references sit in.</summary>
    private const int StockedColumn = 0;

    /// <summary>Small enough that the snapshot of a stocking world takes several chunks.</summary>
    private const int ChunkBytes = 64;

    private const int MaxChunkBytes = 4096;
    private const int MaxUncompressedBytes = 1 << 20;

    /// <summary>A dense ID past every def either pack loads, so no ID table of either state names it.</summary>
    private const int Stray = 99;

    /// <summary>The two sides of the one difference, as the CLI's diff report writes a named reference.</summary>
    private const string TwoThingsAsJson = """{"first":"sample:thing-swap","second":"sample:thing-spare"}""";

    private static readonly NamespacedId StockId = new("remap:stock");

    /// <summary>A def the mod moves the dense ID of, by bringing in one whose name sorts before it.</summary>
    private static readonly NamespacedId Moved = new("sample:thing-swap");

    private static readonly StateLimits Limits = StateLimits.Of(defaultPageSize: 20, largestPageSize: 100);

    private static readonly string[] TwoThingsNamed =
        ["remap:stock row 1 field 0: sample:thing-swap and sample:thing-spare"];

    private static readonly string[] TheStrayRow = ["remap:stock row 2 field 0: 99 and 99"];

    private static string ModFolder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    // The two states hold one thing under two numbers, each the number its own run gave it. The bug this
    // catches is a diff that reads the numbers as the values they are, which makes every reference in a save
    // written before a mod was added look like a reference to something else.
    [Test]
    public void Between_TwoSnapshotsNamingOneThingUnderTwoNumbers_ListsNothing()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        var first = Stocked(saved, ReferenceTo(saved, Moved));
        var second = Stocked(now, ReferenceTo(now, Moved));
        using var firstHost = new SnapshotHost(defs: saved, checksStoreAccess: false);
        using var secondHost = new SnapshotHost(defs: now, checksStoreAccess: false);

        var differences = Diff(first, second, Built(firstHost), Built(secondHost));

        Assert.Multiple(() =>
        {
            Assert.That(
                SampleContent.SlotOf(now, Moved),
                Is.Not.EqualTo(SampleContent.SlotOf(saved, Moved)),
                "The two loads give the thing the same dense ID, so this test proves nothing about numbering.");
            Assert.That(Lines(differences), Is.Empty);
        });
    }

    // Both states are restored into worlds of this run's content, so a load puts the elder one's references
    // on this run's numbering and no field of either parts. The bug this catches is the fallback that names
    // a store whose bytes differ while no field does: the bytes differ by the numbering alone.
    [Test]
    public void Between_ASnapshotRestoredOntoTheOthersNumbering_ListsNothing()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        var elder = Stocked(saved, ReferenceTo(saved, Moved));
        var current = Stocked(now, ReferenceTo(now, Moved));
        using var firstHost = new SnapshotHost(defs: now, checksStoreAccess: false);
        using var secondHost = new SnapshotHost(defs: now, checksStoreAccess: false);

        var differences = Diff(elder, current, Built(firstHost), Built(secondHost));

        Assert.That(Lines(differences), Is.Empty);
    }

    // The one difference reads as what a modder or a player can act on: the two things by the pack and the
    // name their packs give them, not by the numbers one run of the engine happened to hand out.
    [Test]
    public void Between_TwoSnapshotsNamingDifferentThings_ListsBothByPackAndName()
    {
        var defs = SampleContent.Loaded();
        var first = Stocked(defs, ReferenceTo(defs, Moved));
        var second = Stocked(defs, ReferenceTo(defs, SampleContent.Spare));
        using var firstHost = new SnapshotHost(defs: defs, checksStoreAccess: false);
        using var secondHost = new SnapshotHost(defs: defs, checksStoreAccess: false);

        var differences = Diff(first, second, Built(firstHost), Built(secondHost));

        Assert.That(
            Lines(differences),
            Is.EqualTo(TwoThingsNamed));
    }

    // A number no ID table of either state names is identity in neither, so the two states holding the same
    // number says nothing about holding the same content. The bug this catches is a diff that takes two such
    // numbers for the same thing, which is what the dense IDs of a run that is gone look like.
    [Test]
    public void Between_TwoSnapshotsHoldingAReferenceNeitherIdTableNames_ListsItAsADifference()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        var first = Stocked(saved, ReferenceTo(saved, Moved), ContentRef.Of(Stray));
        var second = Stocked(now, ReferenceTo(now, Moved), ContentRef.Of(Stray));
        using var firstHost = new SnapshotHost(defs: saved, checksStoreAccess: false);
        using var secondHost = new SnapshotHost(defs: now, checksStoreAccess: false);

        var differences = Diff(first, second, Built(firstHost), Built(secondHost));

        Assert.That(
            Lines(differences),
            Is.EqualTo(TheStrayRow));
    }

    // What an agent reading the diff as JSON sees of a content reference (.claude/rules/visibility.md): the
    // pack and the name, in quotes, and not the number this run gave it, which means nothing to the next run.
    [Test]
    public void Between_TwoSnapshotsNamingDifferentThings_WritesBothNamesAsJsonStrings()
    {
        var defs = SampleContent.Loaded();
        var first = Stocked(defs, ReferenceTo(defs, Moved));
        var second = Stocked(defs, ReferenceTo(defs, SampleContent.Spare));
        using var firstHost = new SnapshotHost(defs: defs, checksStoreAccess: false);
        using var secondHost = new SnapshotHost(defs: defs, checksStoreAccess: false);

        var differences = Diff(first, second, Built(firstHost), Built(secondHost));

        Assert.That(JsonOf(differences[0]), Is.EqualTo(TwoThingsAsJson));
    }

    // The two sides of one difference as the CLI's diff report writes them, so the test reads what an agent
    // reading `econ diff --json` reads.
    private static string JsonOf(StateDifference difference)
    {
        using var written = new MemoryStream();
        using (var writer = new Utf8JsonWriter(written))
        {
            writer.WriteStartObject();
            difference.First!.Value.WriteTo(writer, "first");
            difference.Second!.Value.WriteTo(writer, "second");
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(written.GetBuffer(), 0, (int)written.Length);
    }

    private static ContentRef ReferenceTo(DefDatabase defs, NamespacedId id) =>
        SampleContent.ReferenceTo(defs, id);

    /// <summary>
    /// A snapshot of a world over <paramref name="defs"/> whose stock store holds <paramref name="good"/>,
    /// and <paramref name="stray"/> in the row after it where a test passes one.
    /// </summary>
    private static byte[] Stocked(DefDatabase defs, ContentRef good, ContentRef? stray = null)
    {
        using var host = new SnapshotHost(defs: defs, checksStoreAccess: false);
        var world = Built(host, out var stock);
        var column = stock.Write<ContentRef>(StockedColumn);
        column[StockedRow] = good;
        column[StrayRow] = stray ?? ContentRef.None;
        world.Advance();
        return WrittenSnapshot.BytesOf(world, ChunkBytes);
    }

    private static StateDifferences Diff(byte[] first, byte[] second, World firstWorld, World secondWorld) =>
        SavedWorldStateDiff.Between(
            new MemoryStream(first),
            new MemoryStream(second),
            MaxChunkBytes,
            MaxUncompressedBytes,
            firstWorld,
            secondWorld,
            Limits.FirstPage);

    private static World Built(SnapshotHost host) => Built(host, out _);

    private static World Built(SnapshotHost host, out TableStore stock)
    {
        TableStore built = null!;
        var world = host.Build([new RegisteringModule(
            "remap:stores",
            builder => built = builder.AddTableStore(StockId, Rows, typeof(ContentRef), typeof(long)))]);
        stock = built;
        return world;
    }

    private static string[] Lines(StateDifferences differences)
    {
        var lines = new string[differences.Count];
        for (var at = 0; at < lines.Length; at++)
        {
            lines[at] = differences[at].ToString();
        }

        return lines;
    }
}
