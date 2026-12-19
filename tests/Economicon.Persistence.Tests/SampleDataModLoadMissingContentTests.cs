// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Sim.Tests;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What a game's own load call does with a save whose state refers to content no pack loaded here holds
/// (work/m3-save-pack-changes/goal.md, "Save after a needed mod is removed"): the read ends with the list of
/// what is missing instead of a restore, so the game can tell the player which packs the save wants.
/// </summary>
public class SampleDataModLoadMissingContentTests
{
    private const int Rows = 2;

    /// <summary>The column of the store that holds a reference; the other holds a plain number.</summary>
    private const int ReferenceColumn = 0;

    /// <summary>How many ticks the world a save is written of has run, so a refused load would show.</summary>
    private const int FewTicks = 3;

    /// <summary>The pack the mod's own defs are under: gone whole from a load of the base pack alone.</summary>
    private const string ModPack = "sample.mod";

    private static readonly NamespacedId StockId = new("missing:stock");

    /// <summary>A def the data mod brings in under its own pack, which a load of the base pack alone has not.</summary>
    private static readonly NamespacedId Added = new("sample.mod:thing-added");

    private static string ModFolder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    // A game loads on its own worker and decides what to do with what comes back, so the missing list has to
    // reach it from the public load call rather than only from an exception message. The bug this catches is
    // a loader that swallows the list, leaving a game with nothing to show but "the save would not read".
    [Test]
    public void ReadTheSave_OfASaveNeedingContentOfAPackThatIsGone_GivesBackEveryMissingPackAndName()
    {
        using var from = new LoadStream(ASaveOfAWorldHoldingAReferenceToTheMod());
        using var intoHost = new SnapshotHost(defs: SampleContent.Loaded(), checksStoreAccess: false);
        var load = new SaveLoad(from, Built(intoHost, out _), Saves.Limits);

        var missing = load.ReadTheSave();

        Assert.That(missing, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(missing!.Packs, Is.EqualTo(new[] { ModPack }));
            Assert.That(missing.Ids, Is.EqualTo(new[] { new MissingContentId(Added, 1, 0) }));
            Assert.That(missing.Reason, Does.Contain(ModPack).And.Contain("1 in state"));
        });
    }

    // Nothing of the world may change before the whole save is known to be restorable, and a host that asks
    // for the restore anyway must be told the save was never read. The bug this catches is a loader that
    // keeps the save after a refused remap, restoring a world whose references name nothing.
    [Test]
    public void RestoreTheWorld_AfterAReadThatFoundMissingContent_RefusesAndLeavesTheWorldUntouched()
    {
        using var from = new LoadStream(ASaveOfAWorldHoldingAReferenceToTheMod());
        using var intoHost = new SnapshotHost(defs: SampleContent.Loaded(), checksStoreAccess: false);
        var into = Built(intoHost, out var stock);
        var load = new SaveLoad(from, into, Saves.Limits);

        Assert.That(load.ReadTheSave(), Is.Not.Null);

        Assert.Multiple(() =>
        {
            Assert.Throws<InvalidOperationException>(() => load.RestoreTheWorld());
            Assert.That(into.Tick, Is.Zero, "The save was written of a world that had run its ticks.");
            Assert.That(stock.Read<ContentRef>(ReferenceColumn)[0], Is.EqualTo(default(ContentRef)));
        });
    }

    /// <summary>
    /// A save of a world over the base pack and the data mod, one row of its store referring to a def the mod
    /// alone brings: what a world over the base pack alone cannot be given at all.
    /// </summary>
    private static byte[] ASaveOfAWorldHoldingAReferenceToTheMod()
    {
        var defs = SampleContent.Of(BasePack.Folder, ModFolder);
        using var host = new SnapshotHost(defs: defs, checksStoreAccess: false);
        var world = Built(host, out var stock);
        stock.Write<ContentRef>(ReferenceColumn)[0] = SampleContent.ReferenceTo(defs, Added);
        for (var tick = 0; tick < FewTicks; tick++)
        {
            world.Advance();
        }

        return Saves.BytesOf(
            WorldSnapshot.Of(world), Saves.ModulesOf(world), SavedStoreVersion.AllOf(world), session: null);
    }

    private static World Built(SnapshotHost host, out TableStore stock)
    {
        TableStore built = null!;
        var world = host.Build([new RegisteringModule("missing:stores", builder =>
            built = builder.AddTableStore(StockId, Rows, typeof(ContentRef), typeof(long)))]);
        stock = built;
        return world;
    }
}
