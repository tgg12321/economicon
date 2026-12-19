// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a world does with the content references of a saved state whose dense IDs are not this run's
/// (work/m3-save-pack-changes/goal.md): a dense ID means nothing outside the run that gave it, so a load
/// pairs the saved numbers with the names the save carries beside them and writes this run's numbers in
/// their place, before any store is restored.
/// </summary>
public class SampleDataModRestoreRemapTests
{
    private const int Rows = 3;

    private static readonly NamespacedId StockId = new("remap:stock");

    private static readonly NamespacedId HeldId = new("remap:held");

    // The def a test points at: the mod below replaces it whole and drops another def whose name sorts
    // before it, so this one's dense ID is not the same in the two loads.
    private static readonly NamespacedId Moved = new("sample:thing-swap");

    // A pack that drops a def the base pack holds and adds one of its own, which moves the dense IDs of the
    // defs loaded after them: a save of the base pack alone names content this run numbers otherwise.
    private static string ModFolder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    [Test]
    public void Restore_OfASaveWhoseContentMoved_PutsATableColumnsReferenceOnTheSameName()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        using var savedHost = new WorldHost(checksStoreAccess: false) { Defs = saved };
        using var nowHost = new WorldHost(checksStoreAccess: false) { Defs = now };
        var was = Built(savedHost);
        was.Stock.Write<ContentRef>(0)[1] = SampleContent.ReferenceTo(saved, Moved);
        var state = SavedWorldState.SnapshotOf(was.World).WithContentOf(saved);
        var world = Built(nowHost);

        world.World.Restore(state);

        Assert.Multiple(() =>
        {
            Assert.That(
                SampleContent.SlotOf(now, Moved),
                Is.Not.EqualTo(SampleContent.SlotOf(saved, Moved)),
                "The two loads give the thing the same dense ID, so this test proves no remap.");
            Assert.That(
                world.Stock.Read<ContentRef>(0)[1],
                Is.EqualTo(SampleContent.ReferenceTo(now, Moved)));
        });
    }

    [Test]
    public void Restore_OfASaveWhoseContentMoved_PutsAComponentsReferenceFieldOnTheSameName()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        using var savedHost = new WorldHost(checksStoreAccess: false) { Defs = saved };
        using var nowHost = new WorldHost(checksStoreAccess: false) { Defs = now };
        var was = Built(savedHost);
        var staged = was.World.EntityTables.Stage(was.Holding);
        was.Held.Stage(staged, new Held(40, SampleContent.ReferenceTo(saved, Moved)));
        var entities = StructuralChanges.Apply(was.World, [], staged);
        var state = SavedWorldState.SnapshotOf(was.World).WithContentOf(saved);
        var world = Built(nowHost);

        world.World.Restore(state);

        Assert.That(
            world.Held.Read(entities[0]),
            Is.EqualTo(new Held(40, SampleContent.ReferenceTo(now, Moved))));
    }

    [Test]
    public void Restore_OfASaveHoldingAReferenceToNoContent_LeavesItAtNoContent()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        using var savedHost = new WorldHost(checksStoreAccess: false) { Defs = saved };
        using var nowHost = new WorldHost(checksStoreAccess: false) { Defs = now };
        var was = Built(savedHost);
        var staged = was.World.EntityTables.Stage(was.Holding);
        was.Held.Stage(staged, new Held(7, ContentRef.None));
        var entities = StructuralChanges.Apply(was.World, [], staged);
        var state = SavedWorldState.SnapshotOf(was.World).WithContentOf(saved);
        var world = Built(nowHost);

        world.World.Restore(state);

        Assert.Multiple(() =>
        {
            Assert.That(world.Stock.Read<ContentRef>(0)[0], Is.EqualTo(ContentRef.None));
            Assert.That(world.Held.Read(entities[0]), Is.EqualTo(new Held(7, ContentRef.None)));
        });
    }

    private static (World World, TableStore Stock, Component<Held> Held, Archetype Holding) Built(WorldHost host)
    {
        TableStore stock = null!;
        Component<Held> held = null!;
        Archetype holding = null!;
        var world = host.Build([new RegisteringModule("remap:stores", builder =>
        {
            stock = builder.AddTableStore(StockId, Rows, typeof(ContentRef), typeof(long));
            held = builder.AddComponent<Held>(HeldId);
            holding = builder.AddArchetype(held);
        })]);
        return (world, stock, held, holding);
    }

    /// <summary>
    /// What an entity holds: how much of a thing, and which thing. The number comes first, so the reference
    /// sits at an offset of its own rather than at the start of the value.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Held(long Count, ContentRef Good);
}
