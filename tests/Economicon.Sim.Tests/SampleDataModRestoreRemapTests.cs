// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Sim.Tests;

/// <summary>
/// What a world does with the content references of a saved state whose dense IDs are not this run's
/// (work/m3-save-pack-changes/goal.md): a dense ID means nothing outside the run that gave it, so a load
/// pairs the saved numbers with the names the save carries beside them and writes this run's numbers in
/// their place, before any store is restored. A reference to content no pack loaded here holds cannot be
/// put right at all: the load is refused with the list of what is missing, and the world is untouched.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class SampleDataModRestoreRemapTests
{
    private const int Rows = 3;

    private const int WarmUpRuns = 2;

    private const int MeasuredRuns = 5;

    private const int ContentRefBytes = 8;

    /// <summary>The row of the stock store a queued command puts its thing in.</summary>
    private const int StockedRow = 1;

    /// <summary>The row of the ledger a queued posting posts to.</summary>
    private const int PostedRow = 2;

    /// <summary>The amount that posting carries, which the row then reads as.</summary>
    private const long Posted = 7;

    // Enough references that a per-reference allocation of a single byte would show up many times over.
    private const int ManyReferences = 100_000;

    // A number put in the world a refused load was meant to go into, to see that it is still there after.
    private const long HeldBeforeTheLoad = 404;

    // The pack the mod's own defs are under: the pack a save of the two needs and a load of the base alone
    // has not at all.
    private const string ModPack = "sample.mod";

    // The base pack's own ID: the other pack a save of the two needs, and one a world over no content has
    // not either.
    private const string BasePackName = "sample";

    private static readonly NamespacedId StockId = new("remap:stock");

    private static readonly NamespacedId HeldId = new("remap:held");

    // The action a command of the test's own type runs, and the type: a payload that carries a content
    // reference, which a saved queue holds the saving run's numbering of.
    private static readonly NamespacedId StockingId = new("remap:stocking");

    // The def a test points at: the mod below replaces it whole and drops another def whose name sorts
    // before it, so this one's dense ID is not the same in the two loads.
    private static readonly NamespacedId Moved = new("sample:thing-swap");

    // Two defs the mod brings in under its own name: content a save of the two packs holds and a world over
    // the base pack alone cannot be given at all.
    private static readonly NamespacedId Added = new("sample.mod:thing-added");

    private static readonly NamespacedId Gated = new("sample.mod:thing-gated");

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

    // A command queued for a tick the saved world had not run carries its payload as the saving run numbered
    // its content (goal.md, "Command log remapped"). The bug this catches is a queue restored byte for byte,
    // whose command would act on whatever this run gives the saved number.
    [Test]
    public void Restore_OfASaveWhoseQueuedCommandRefersToContentThatMoved_ActsOnTheSameContent()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        using var savedHost = new WorldHost(checksStoreAccess: false) { Defs = saved };
        using var nowHost = new WorldHost(checksStoreAccess: false) { Defs = now };
        var was = Built(savedHost);
        was.World.Submit(
            StockingId,
            playerSlot: 0,
            was.World.Tick,
            sequence: 0,
            new Stocking(StockedRow, SampleContent.ReferenceTo(saved, Moved)),
            Stocking.Write);

        var state = SavedWorldState.SnapshotOf(was.World).WithContentOf(saved);
        var world = Built(nowHost);

        world.World.Restore(state);
        world.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(world.World.RejectedCommandCount, Is.Zero);
            Assert.That(
                world.Stock.Read<ContentRef>(0)[StockedRow],
                Is.EqualTo(SampleContent.ReferenceTo(now, Moved)));
        });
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

    [Test]
    public void Restore_OfASaveHoldingAReferenceToContentThisRunHasNot_IsRefusedAndTheWorldKeepsTicking()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        using var savedHost = new WorldHost(checksStoreAccess: false) { Defs = saved };
        using var nowHost = new WorldHost(checksStoreAccess: false) { Defs = now };
        var was = Built(savedHost);
        was.Stock.Write<ContentRef>(0)[1] = SampleContent.ReferenceTo(saved, SampleContent.Spare);
        var state = SavedWorldState.SnapshotOf(was.World).WithContentOf(saved);
        var world = Built(nowHost);
        world.Stock.Write<long>(1)[1] = HeldBeforeTheLoad;

        var refusal = Assert.Throws<ByteFormatException>(() => world.World.Restore(state));
        world.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain("sample:thing-spare").And.Contain("1 in state"));
            Assert.That(world.Stock.Read<long>(1)[1], Is.EqualTo(HeldBeforeTheLoad));
            Assert.That(world.Stock.Read<ContentRef>(0)[1], Is.EqualTo(ContentRef.None));
            Assert.That(world.World.Tick, Is.EqualTo(1));
        });
    }

    // A world built over no content at all is every pack of the save gone at once, not a world whose
    // numbering happens to match: nothing of the save can be put on a numbering that numbers nothing, so the
    // load is refused like any other. The bug this catches is a remap skipped because the world holds no
    // content, which restores every saved number verbatim and reports the load a success.
    [Test]
    public void Restore_IntoAWorldOverNoContentAtAll_IsRefused()
    {
        var saved = SampleContent.Loaded();
        using var savedHost = new WorldHost(checksStoreAccess: false) { Defs = saved };
        using var nowHost = new WorldHost(checksStoreAccess: false) { Defs = DefDatabase.None() };
        var was = Built(savedHost);
        was.Stock.Write<ContentRef>(0)[1] = SampleContent.ReferenceTo(saved, Moved);
        var state = SavedWorldState.SnapshotOf(was.World).WithContentOf(saved);
        var world = Built(nowHost);
        world.Stock.Write<long>(1)[1] = HeldBeforeTheLoad;

        var refusal = Assert.Throws<ByteFormatException>(() => world.World.Restore(state));
        world.World.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(refusal!.Message, Does.Contain(Moved.ToString()).And.Contain("1 in state"));
            Assert.That(world.Stock.Read<long>(1)[1], Is.EqualTo(HeldBeforeTheLoad));
            Assert.That(world.Stock.Read<ContentRef>(0)[1], Is.EqualTo(ContentRef.None));
            Assert.That(world.World.Tick, Is.EqualTo(1));
        });
    }

    // The same world over no content, read for the list a game shows: every pack of the save is gone, so
    // both of them are named, each missing name with its own count. The bug this catches is a refusal that
    // names the content but not the packs the player would have to fetch to load the save at all.
    [Test]
    public void RemapWhatWasChecked_IntoAWorldOverNoContentAtAll_ListsEveryPackAndNameWithItsReferences()
    {
        var saved = SampleContent.Of(BasePack.Folder, ModFolder);
        using var savedHost = new WorldHost(checksStoreAccess: false) { Defs = saved };
        using var nowHost = new WorldHost(checksStoreAccess: false) { Defs = DefDatabase.None() };
        var was = Built(savedHost);
        var stocked = was.Stock.Write<ContentRef>(0);
        stocked[0] = SampleContent.ReferenceTo(saved, Added);
        stocked[1] = SampleContent.ReferenceTo(saved, Moved);
        var staged = was.World.EntityTables.Stage(was.Holding);
        was.Held.Stage(staged, new Held(1, SampleContent.ReferenceTo(saved, Gated)));
        _ = StructuralChanges.Apply(was.World, [], staged);
        var state = SavedWorldState.SnapshotOf(was.World).WithContentOf(saved);
        var world = Built(nowHost);
        world.World.CheckARestoreFrom(state, []);

        var missing = world.World.RemapWhatWasChecked();

        Assert.That(missing, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(missing!.Packs, Is.EqualTo(new[] { BasePackName, ModPack }));
            Assert.That(
                missing.Ids,
                Is.EqualTo(new[]
                {
                    new MissingContentId(Added, 1, 0),
                    new MissingContentId(Gated, 1, 0),
                    new MissingContentId(Moved, 1, 0),
                }));
        });
    }

    // A pack the save needed and this run has not is the case a game has to tell a player about, so the
    // refusal has to name the pack as well as the content: what is missing is one pack's whole content here,
    // not a def its own pack dropped. The bug this catches is a list that stops at the first missing
    // reference, or one that counts a reference twice because two stores hold it.
    [Test]
    public void RemapWhatWasChecked_OfASaveNeedingContentOfAPackThatIsGone_ListsEveryPackAndNameWithItsReferences()
    {
        var saved = SampleContent.Of(BasePack.Folder, ModFolder);
        var now = SampleContent.Loaded();
        using var savedHost = new WorldHost(checksStoreAccess: false) { Defs = saved };
        using var nowHost = new WorldHost(checksStoreAccess: false) { Defs = now };
        var was = Built(savedHost);
        var stocked = was.Stock.Write<ContentRef>(0);
        stocked[0] = SampleContent.ReferenceTo(saved, Added);
        stocked[1] = SampleContent.ReferenceTo(saved, Added);
        stocked[2] = SampleContent.ReferenceTo(saved, Added);
        var staged = was.World.EntityTables.Stage(was.Holding);
        was.Held.Stage(staged, new Held(1, SampleContent.ReferenceTo(saved, Gated)));
        _ = StructuralChanges.Apply(was.World, [], staged);
        var state = SavedWorldState.SnapshotOf(was.World).WithContentOf(saved);
        var world = Built(nowHost);
        world.World.CheckARestoreFrom(state, []);

        var missing = world.World.RemapWhatWasChecked();

        Assert.That(missing, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(missing!.Packs, Is.EqualTo(new[] { ModPack }));
            Assert.That(
                missing.Ids,
                Is.EqualTo(new[] { new MissingContentId(Added, 3, 0), new MissingContentId(Gated, 1, 0) }));
        });
    }

    // The other way a reference goes missing: the pack that named it is loaded and no longer holds that def.
    // Nothing is to be done about the pack, so listing it would send a game after a pack the player has. The
    // bug this catches is a list that names the pack of every missing name.
    [Test]
    public void RemapWhatWasChecked_OfASaveNeedingADefItsOwnPackNoLongerHolds_ListsTheContentAndNoPack()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        using var savedHost = new WorldHost(checksStoreAccess: false) { Defs = saved };
        using var nowHost = new WorldHost(checksStoreAccess: false) { Defs = now };
        var was = Built(savedHost);
        was.Stock.Write<ContentRef>(0)[1] = SampleContent.ReferenceTo(saved, SampleContent.Spare);
        var state = SavedWorldState.SnapshotOf(was.World).WithContentOf(saved);
        var world = Built(nowHost);
        world.World.CheckARestoreFrom(state, []);

        var missing = world.World.RemapWhatWasChecked();

        Assert.That(missing, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(missing!.Packs, Is.Empty);
            Assert.That(missing.Ids, Is.EqualTo(new[] { new MissingContentId(SampleContent.Spare, 1, 0) }));
        });
    }

    // A save names every def the saving run held, whether its state refers to it or not, so a pack that is
    // gone must not make the save unloadable on its own (goal.md, "Removing an unused pack still permits
    // loading"). The bug this catches is a load refused by the saved pack list or by the names in the ID
    // table rather than by the references in the state.
    [Test]
    public void Restore_OfASaveNamingContentOfAPackThatIsGoneButReferringToNone_LoadsOntoThisRunsNumbering()
    {
        var saved = SampleContent.Of(BasePack.Folder, ModFolder);
        var now = SampleContent.Loaded();
        using var savedHost = new WorldHost(checksStoreAccess: false) { Defs = saved };
        using var nowHost = new WorldHost(checksStoreAccess: false) { Defs = now };
        var was = Built(savedHost);
        was.Stock.Write<ContentRef>(0)[1] = SampleContent.ReferenceTo(saved, Moved);
        var state = SavedWorldState.SnapshotOf(was.World).WithContentOf(saved);
        var world = Built(nowHost);

        world.World.Restore(state);

        Assert.That(
            world.Stock.Read<ContentRef>(0)[1],
            Is.EqualTo(SampleContent.ReferenceTo(now, Moved)));
    }

    [Test]
    public void RestoreWhatWasChecked_AfterARefusedRemap_RefusesToRestoreAnything()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        using var savedHost = new WorldHost(checksStoreAccess: false) { Defs = saved };
        using var nowHost = new WorldHost(checksStoreAccess: false) { Defs = now };
        var was = Built(savedHost);
        was.Stock.Write<ContentRef>(0)[1] = SampleContent.ReferenceTo(saved, SampleContent.Spare);
        var state = SavedWorldState.SnapshotOf(was.World).WithContentOf(saved);
        var world = Built(nowHost);
        world.Stock.Write<long>(1)[1] = HeldBeforeTheLoad;
        world.World.CheckARestoreFrom(state, []);

        Assert.That(world.World.RemapWhatWasChecked(), Is.Not.Null);

        Assert.Multiple(() =>
        {
            Assert.Throws<InvalidOperationException>(() => world.World.RestoreWhatWasChecked());
            Assert.That(world.Stock.Read<long>(1)[1], Is.EqualTo(HeldBeforeTheLoad));
        });
    }

    // What a queued command refers to counts towards the load's refusal as the state's own references do,
    // and is counted apart so a game can tell a player that content is only wanted by an order still waiting
    // (questions.md, A1). The bug this catches is a queue walked for its numbers but not for what is gone,
    // which would let a load accept a command whose content no pack holds and act on nothing.
    [Test]
    public void RemapWhatWasChecked_OfASaveWhoseQueuedCommandNeedsContentThatIsGone_CountsItApartFromTheState()
    {
        var saved = SampleContent.Of(BasePack.Folder, ModFolder);
        var now = SampleContent.Loaded();
        using var savedHost = new WorldHost(checksStoreAccess: false) { Defs = saved };
        using var nowHost = new WorldHost(checksStoreAccess: false) { Defs = now };
        var was = Built(savedHost);
        was.Stock.Write<ContentRef>(0)[0] = SampleContent.ReferenceTo(saved, Added);
        was.World.Submit(
            StockingId,
            playerSlot: 0,
            was.World.Tick,
            sequence: 0,
            new Stocking(StockedRow, SampleContent.ReferenceTo(saved, Added)),
            Stocking.Write);
        was.World.Submit(
            StockingId,
            playerSlot: 0,
            was.World.Tick,
            sequence: 1,
            new Stocking(StockedRow, SampleContent.ReferenceTo(saved, Gated)),
            Stocking.Write);
        var state = SavedWorldState.SnapshotOf(was.World).WithContentOf(saved);
        var world = Built(nowHost);
        world.World.CheckARestoreFrom(state, []);

        var missing = world.World.RemapWhatWasChecked();

        Assert.That(missing, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(
                missing!.Ids,
                Is.EqualTo(new[] { new MissingContentId(Added, 1, 1), new MissingContentId(Gated, 0, 1) }));
            Assert.That(missing.Reason, Does.Contain("1 in state, 1 in commands").And.Contain("1 in commands"));
        });
    }

    // A payload that declares no content reference is nobody's numbering: the remap leaves its bytes alone.
    // The bug this catches is a remap that rewrites the first eight bytes of every queued payload, which
    // would turn a posting's row and amount into whatever this run numbers that pair.
    [Test]
    public void Restore_OfASaveWhoseQueuedCommandCarriesNoContentReference_ReplaysItByteForByte()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        using var savedHost = new WorldHost(checksStoreAccess: false) { Defs = saved };
        using var nowHost = new WorldHost(checksStoreAccess: false) { Defs = now };
        var was = savedHost.Build([new PostingsModule()]);
        was.Submit(
            new NamespacedId(PostingsModule.Post),
            playerSlot: 0,
            was.Tick,
            sequence: 0,
            new Posting(PostedRow, Posted),
            Posting.Write);
        var state = SavedWorldState.SnapshotOf(was).WithContentOf(saved);
        var postings = new PostingsModule();
        var world = nowHost.Build([postings]);

        world.Restore(state);
        world.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(
                SampleContent.ReferenceTo(saved, Moved),
                Is.Not.EqualTo(SampleContent.ReferenceTo(now, Moved)),
                "The two loads number this content alike, so this test proves nothing.");
            Assert.That(world.RejectedCommandCount, Is.Zero);
            Assert.That(postings.Values[PostedRow], Is.EqualTo(Posted));
        });
    }

    // The remap writes where the command's input says a reference lies and nowhere else, so a payload whose
    // other bytes happen to read as a reference keeps them. The bug this catches is a remap that takes the
    // start of every payload for a reference, which would rewrite a posting's row and amount.
    [Test]
    public void RewriteCommandPayload_OfATypeDeclaringNoReference_LeavesBytesThatReadAsContentPut()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        var remap = ContentRemap.NeededFor(SavedWorldState.ContentNamesOf(saved), now)!;
        var payload = BytesOf(SampleContent.ReferenceTo(saved, Moved));

        remap.RewriteCommandPayload(payload, [], StockingId);

        Assert.That(payload, Is.EqualTo(BytesOf(SampleContent.ReferenceTo(saved, Moved))));
    }

    // The same bytes with the same remap, declared as a reference this time: what the test above proves is
    // left alone is what this one proves is rewritten, so neither of them is proving nothing.
    [Test]
    public void RewriteCommandPayload_OfATypeDeclaringAReference_PutsItOnThisRunsNumbering()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        var remap = ContentRemap.NeededFor(SavedWorldState.ContentNamesOf(saved), now)!;
        var payload = BytesOf(SampleContent.ReferenceTo(saved, Moved));

        remap.RewriteCommandPayload(payload, [0], StockingId);

        Assert.That(payload, Is.EqualTo(BytesOf(SampleContent.ReferenceTo(now, Moved))));
    }

    [Test]
    public void Rewrite_OverManyReferences_AllocatesNothingPerReference()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        var remap = ContentRemap.NeededFor(SavedWorldState.ContentNamesOf(saved), now)!;
        var references = SampleContent.ReferenceTo(saved, Moved);
        var bytes = new byte[ManyReferences * ContentRefBytes];

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => Rewritten(remap, bytes, references));

        Assert.Multiple(() =>
        {
            Assert.That(remap, Is.Not.Null, "Nothing moved between the two loads, so this test proves nothing.");
            Assert.That(allocated, Is.Zero);
        });
    }

    // The same walk over references to content that is gone, which a load counts rather than stopping at:
    // counting a reference must not allocate either, since a save of a world over a pack that was removed
    // holds as many of them as it holds references.
    [Test]
    public void Rewrite_OverManyReferencesToContentThisRunHasNot_AllocatesNothingPerReference()
    {
        var saved = SampleContent.Of(BasePack.Folder, ModFolder);
        var now = SampleContent.Loaded();
        var remap = ContentRemap.NeededFor(SavedWorldState.ContentNamesOf(saved), now)!;
        var references = SampleContent.ReferenceTo(saved, Added);
        var bytes = new byte[ManyReferences * ContentRefBytes];

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => Rewritten(remap, bytes, references));

        Assert.Multiple(() =>
        {
            Assert.That(remap.WhatIsMissing(), Is.Not.Null, "Nothing is missing, so this test proves nothing.");
            Assert.That(allocated, Is.Zero);
        });
    }

    // The first of the two loads that are still left to read the saved bytes themselves (questions.md, A4):
    // a save written before a save named its content, which gives the loader no names to go by at all. The
    // bug this catches is a loader that walks and copies every store of a save that names nothing.
    [Test]
    public void NeededFor_OfASaveThatNamedNoContent_IsNoRemap()
    {
        Assert.That(ContentRemap.NeededFor(null, SampleContent.Loaded()), Is.Null);
    }

    // The other one: the common load, a save opened over the content it was made with. The bug this catches
    // is a loader that copies and walks every reference-holding store when there is nothing to rewrite.
    [Test]
    public void NeededFor_OfASaveWhoseEveryNameStillHasItsSavedNumber_IsNoRemap()
    {
        var defs = SampleContent.Loaded();

        Assert.That(ContentRemap.NeededFor(SavedWorldState.ContentNamesOf(defs), defs), Is.Null);
    }

    /// <summary>One reference as the bytes a payload or a store holds it as.</summary>
    private static byte[] BytesOf(ContentRef reference)
    {
        var bytes = new byte[ContentRefBytes];
        MemoryMarshal.Write(bytes, in reference);
        return bytes;
    }

    // The walk a load runs over one store's references, with the saved references written back first: the
    // walk leaves this run's numbers behind, which a saved state does not name.
    private static void Rewritten(ContentRemap remap, byte[] bytes, ContentRef reference)
    {
        MemoryMarshal.Cast<byte, ContentRef>(bytes.AsSpan()).Fill(reference);
        remap.Rewrite(bytes, 0, ContentRefBytes, ManyReferences, StockId);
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
            var stocking = builder.AddAction(
                new ActionDeclaration<Stocking>(StockingId, new StockingAction(stock, Rows))
                {
                    Writes = [StockId],
                });

            builder.AddCommandType(StockingId, stocking, Stocking.Read);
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
