// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Economicon.Core;
using Economicon.Core.Tests.Jobs;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The one immutable store a load leaves behind: every def of every pack under a slot - the dense integer
/// state refers to content by (design section 4.3) - looked up by that slot or by its <c>pack:name</c>, shared
/// by as many holders as ask for it and changed by none of them (design section 4.1). The slot order is pack
/// load order and then the def's own ID inside its pack (work/m3-defs-database/questions.md, A4), so it is a
/// function of the loaded content alone: not of the order a file system lists files, not of the thread count,
/// not of the culture.
/// </summary>
// Apart from the fixtures that run in parallel: one of these measures allocation (Allocation.Measure).
[NonParallelizable]
public class DefDatabaseTests
{
    private const string OneFile = "defs/one.json";
    private const string AnotherFile = "defs/two.json";

    // Two IDs whose keys collide through the index's own key function, NamespacedId.GetHashCode: a key match
    // is never enough to name a def, so each of these has to find its own (progress.md, T1, the index).
    private const string OneOfAColliding = "pack:n96371";
    private const string TheOtherColliding = "pack:n104470";

    private const int EightThreads = 8;

    // Enough runs that a byte allocated on one read shows, and few enough to stay well inside the fast
    // tier's second, as the engine's other allocation tests are run (FixedMathLoadTests).
    private const int WarmUpRuns = 1;
    private const int MeasuredRuns = 3;

    /// <summary>The field the <c>pack:name</c> index sits in, which a read by slot never loads.</summary>
    private const string TheIndexsField = "_slotOf";

    private static readonly string[] TheBasePacksDefsThenTheMods =
        ["base:thing-b", "base:thing-c", "amod:thing-a"];

    private static readonly int[] TheFirstThreeSlots = [0, 1, 2];

    private static readonly string[] TheTwoDefsOfTheBasePack = ["base:thing-b", "base:thing-c"];

    private static readonly int[] TheFirstTwoSlots = [0, 1];

    /// <summary>
    /// Every public member the database has: all of them read it, none of them changes it. Get is there
    /// twice because a def is read either by its slot or by the reference a field of another def holds,
    /// which carries that same slot (goal.md, T7). Filling an ID table writes into the table the caller
    /// hands in and changes no def of the database (T8). None makes a database of no defs for a world whose
    /// host loaded no content: it is static and returns a new one, so it changes no database anybody holds
    /// (T2). AllOf hands back every def of one type in slot order as its own array, which a game needs to
    /// build a row per def of the content it was loaded with (m7-idle-rules, T1).
    /// </summary>
    private static readonly string[] WhatTheDatabaseOffers =
    [
        nameof(DefDatabase.Count), "Get", "Get", "TryGetSlot", nameof(DefDatabase.TheOnly),
        nameof(DefDatabase.FillContentSection), nameof(DefDatabase.None), "AllOf",
    ];

    /// <summary>A store of a world, standing in for the entries of the table that are not content.</summary>
    private static readonly NamespacedId AStore = new("engine:core-load-level");

    [Test]
    public void Database_ALoadOfTwoPacks_GivesEverySlotToADefAndFindsEachOneByItsName()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);

        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;

        // Written out so that whoever reads the run sees the slots themselves and not only that they held.
        TestContext.Out.WriteLine(string.Join(", ", LabelsBySlot(database).Select((id, slot) => $"{slot} {id}")));
        Assert.Multiple(() =>
        {
            Assert.That(database.Count, Is.EqualTo(3));
            Assert.That(SlotsOf(database, TheBasePacksDefsThenTheMods), Is.EqualTo(TheFirstThreeSlots),
                "pack by pack in load order, and by the def's own ID inside a pack");
            Assert.That(LabelsBySlot(database), Is.EqualTo(TheBasePacksDefsThenTheMods),
                "every slot holds the def the name lookup gave it");
        });
    }

    [Test]
    public void Database_ALoadAStageFoundAFaultIn_IsNoDatabaseAtAll()
    {
        using var folder = TestFolder.Create();
        folder.Write($"base/{PackManifest.FileName}", Manifest("base", null));
        folder.Write($"base/{OneFile}", $"[{ADef("base:thing-a", "1.5")}]");
        using var packs = PackSet.Open([folder.PathOf("base")]);

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.False);
            Assert.That(load.Database, Is.Null, "nothing loads from content a stage refused");
        });
    }

    [Test]
    public void Database_ALaterStageFoundAFaultIn_IsNoDatabaseAtAll()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);

        var load = ContentLoad.Of(packs, Things.Registered(), NoValues, Faulting);

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.False);
            Assert.That(load.Database, Is.Null);
        });
    }

    // The defs of a pack are numbered by their own IDs, so which file each was written in - and in what order
    // the file system handed those files over - cannot reach a slot. The two loads write the same three defs
    // into the two files the other way round, which is the same content listed in the opposite order.
    [Test]
    public void Database_TheSameDefsWrittenIntoTheOppositeFiles_GivesEveryDefTheSameSlot()
    {
        using var oneWay = TestFolder.Create();
        using var theOther = TestFolder.Create();
        using var first = PackOfTwoFiles(oneWay, "base:thing-a", "base:thing-b");
        using var second = PackOfTwoFiles(theOther, "base:thing-b", "base:thing-a");

        var folded = FoldedSlots(ContentLoad.Of(first, Things.Registered(), NoValues).Database!);

        Assert.That(FoldedSlots(ContentLoad.Of(second, Things.Registered(), NoValues).Database!),
            Is.EqualTo(folded));
    }

    // Ordinal comparisons throughout, so the order holds under a culture whose own letter order differs.
    [Test]
    public void Database_ALoadUnderATurkishCulture_GivesEveryDefTheSameSlot()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var folded = FoldedSlots(ContentLoad.Of(packs, Things.Registered(), NoValues).Database!);

        using var turkish = new WhileTheCultureIs(new CultureInfo("tr-TR"));
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;

        Assert.That(FoldedSlots(database), Is.EqualTo(folded));
    }

    [Test]
    public void TryGetSlot_AnIdNobodyLoaded_IsNotFound()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;

        var found = database.TryGetSlot(new NamespacedId("base:thing-nobody-wrote"), out var slot);

        Assert.Multiple(() =>
        {
            Assert.That(found, Is.False);
            Assert.That(slot, Is.Negative, "no slot at all, rather than the first def's");
        });
    }

    // The index searches by a 64-bit hash of the ID's text folded to 32 bits, so two IDs can arrive at the
    // same place in it. Without the whole ID confirmed at each match, one of these would hand back the
    // other's def.
    [Test]
    public void TryGetSlot_TwoIdsWhoseKeysCollide_FindsEachOnesOwnDefAndNeverTheOthers()
    {
        using var folder = TestFolder.Create();
        using var packs = OnePackOf(folder, OneOfAColliding, TheOtherColliding);
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;

        Assert.That(
            new NamespacedId(OneOfAColliding).GetHashCode(),
            Is.EqualTo(new NamespacedId(TheOtherColliding).GetHashCode()),
            "the premise of this test: the index's own key function cannot tell these two apart");
        Assert.Multiple(() =>
        {
            Assert.That(LabelOf(database, OneOfAColliding), Is.EqualTo(OneOfAColliding));
            Assert.That(LabelOf(database, TheOtherColliding), Is.EqualTo(TheOtherColliding));
        });
    }

    [TestCase(3)]
    [TestCase(-1)]
    public void Get_ASlotNoDefHas_ThrowsNamingTheSlotAndHowManyDefsThereAre(int slot)
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;

        var refused = Assert.Throws<ArgumentOutOfRangeException>(() => database.Get<ThingDef>(slot));

        Assert.Multiple(() =>
        {
            Assert.That(refused.Message, Does.Contain(slot.ToString(CultureInfo.InvariantCulture)));
            Assert.That(refused.Message, Does.Contain("3"), "how many defs the database holds");
            Assert.That(refused.ParamName, Is.EqualTo("slot"));
        });
    }

    /// <summary>
    /// A world whose host loaded no content runs on a database of no defs (T2): it holds nothing, knows no
    /// name, and refuses every slot the way a loaded database refuses a slot past its last. A None that held
    /// a stray def, or answered a lookup, would let a world read content nobody loaded.
    /// </summary>
    [Test]
    public void None_TheDatabaseAWorldWithNoContentRunsOn_HoldsNoDefAndRefusesEverySlot()
    {
        var database = DefDatabase.None();

        Assert.Multiple(() =>
        {
            Assert.That(database.Count, Is.Zero);
            Assert.That(database.TryGetSlot(new NamespacedId("base:thing-b"), out var slot), Is.False);
            Assert.That(slot, Is.Negative, "no slot at all, rather than the first def's");
            Assert.That(() => database.Get<ThingDef>(0), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(database, Is.Not.SameAs(DefDatabase.None()), "a world holds no database another world can reach");
        });
    }

    [Test]
    public void Get_ADefTypeOtherThanTheDefsOwn_ThrowsNamingTheSlotAndBothTypes()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;

        var refused = Assert.Throws<InvalidOperationException>(() => database.Get<PartDef>(1));

        Assert.Multiple(() =>
        {
            Assert.That(refused.Message, Does.Contain("1"));
            Assert.That(refused.Message, Does.Contain(nameof(ThingDef)));
            Assert.That(refused.Message, Does.Contain(nameof(PartDef)));
            Assert.That(database.Get<ThingDef>(1).Label, Is.EqualTo("base:thing-c"),
                "the slot still holds its own def and never handed out another's");
        });
    }

    // Every def of one def type, with its own pack:name: how a world reads a def type it must act on each
    // one of - the defaults registered tunables take from content are read this way (goal.md, T5) - and how
    // it names the def at fault in a message. In slot order, so the same content gives the same order on
    // every machine; the name index is enumerated by nothing (.claude/rules/determinism.md). Reads every
    // slot and allocates, as TheOnly does, so it is asked while a world is built and never on a read path.
    [Test]
    public void AllOf_TheDefTypeTheLoadHolds_GivesEveryDefWithItsNameInSlotOrder()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;

        var found = database.AllOf<ThingDef>();

        Assert.Multiple(() =>
        {
            Assert.That(found.Select(each => each.Id.ToString()), Is.EqualTo(TheBasePacksDefsThenTheMods));
            Assert.That(found.Select(each => each.Def.Label), Is.EqualTo(TheBasePacksDefsThenTheMods),
                "every name arrived with the def of its own slot");
        });
    }

    [Test]
    public void AllOf_ADefTypeNoPackDeclared_GivesNothing()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;

        Assert.That(database.AllOf<PartDef>(), Is.Empty,
            "a world whose content gives none of them reads none, rather than another type's defs");
    }

    // Immutable and shared: the defs are read, never written, so no lock and no copy per reader
    // (design section 4.1). A field one thread saw differently from another would be a reader changing
    // something, or a build the readers can see halfway through.
    [Test]
    public void Get_EveryFieldOfEveryDefFromEightThreadsAtOnce_ReadsWhatOneThreadReads()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;
        var alone = FoldedFields(database);
        var folded = new long[EightThreads];

        CallerThreads.RunEachOnItsOwn(EightThreads, thread => folded[thread] = FoldedFields(database));

        Assert.That(folded, Is.All.EqualTo(alone));
    }

    [Test]
    public void Database_HandedToSeveralHoldersAtOnce_IsTheOneDatabaseAndEachReadsTheSameDefs()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;

        Holder[] holders = [new(database), new(database), new(database)];

        Assert.Multiple(() =>
        {
            Assert.That(holders.Select(holder => holder.Database), Is.All.SameAs(database),
                "one database, held by as many as ask for it: a world holds it in m3-world-content");
            Assert.That(holders.Select(holder => holder.LabelOfTheFirst()), Is.All.EqualTo("base:thing-b"));
        });
    }

    // The database is built once and read from then on: a member that changed one would be a pack's content
    // changing under a world that is already running. The declared public API is the other half of this -
    // a new public member fails the build until PublicAPI.Unshipped.txt names it.
    [Test]
    public void Database_HasNoPublicMemberThatCouldChangeItAfterItIsBuilt()
    {
        var members = typeof(DefDatabase).GetMembers(
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);

        Assert.Multiple(() =>
        {
            Assert.That(NamesOf(members), Is.EquivalentTo(WhatTheDatabaseOffers));
            Assert.That(members.OfType<PropertyInfo>().Where(each => each.CanWrite), Is.Empty);
            Assert.That(members.OfType<FieldInfo>(), Is.Empty);
            Assert.That(members.OfType<ConstructorInfo>(), Is.Empty, "a database comes from a load and nowhere else");
        });
    }

    // Design section 7, as the epic reads it: a def declared again by ID in a later pack replaces the earlier
    // one, which is how a data mod changes the base game. The named operations - parent, add, replace, patch
    // and remove - are m3-inheritance-patching's; the repeated ID is what the database itself resolves
    // (questions.md, A8).
    [Test]
    public void Database_ADefIdALaterPackDeclaresAgain_HoldsTheLaterPacksDefAlone()
    {
        using var folder = TestFolder.Create();
        var basePack = PackAt(folder, "base", null, (OneFile, $"[{ADef("base:thing-a", "1")}]"));
        var mod = PackAt(folder, "zmod", "base", (OneFile, $"[{ADef("base:thing-a", "7")}]"));
        using var packs = PackSet.Open([mod, basePack]);

        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;

        Assert.Multiple(() =>
        {
            Assert.That(database.Count, Is.EqualTo(1));
            Assert.That(database.Get<ThingDef>(0).Count, Is.EqualTo(7L), "the later pack's def");
        });
    }

    // A reference field holds the target's dense ID, which is that def's slot, so following a reference and
    // reading a slot are the one lookup: game code that walks from def to def reaches the very record the
    // database holds and never a copy of it. Each def these tests load needs itself, so the def a reference
    // leads to is the def the reference came from (goal.md, T7).
    [Test]
    public void Get_TheReferenceADefsFieldHolds_FindsTheSameDefAsThatDefsSlot()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;
        var bySlot = Enumerable.Range(0, database.Count).Select(database.Get<ThingDef>).ToArray();

        var byReference = bySlot.Select(def => database.Get<ThingDef>(def.Needs)).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(byReference.Select(def => def.Label), Is.EqualTo(TheBasePacksDefsThenTheMods),
                "the reference leads to the def whose name was written in the field");
            Assert.That(byReference.Select((def, slot) => ReferenceEquals(def, bySlot[slot])), Is.All.True,
                "the same def the slot gives, not an equal one");
        });
    }

    // A dense ID means nothing outside the run that assigned it (moddability rule): adding a def whose ID
    // sorts first inside its pack pushes the pack's other defs up a slot, so a slot written down by one load
    // names a different def in the next, while every pack:name still names the def it named. This is why
    // anything written out carries the string ID or the table that maps the integers back (design 4.3).
    [Test]
    public void Database_ADefAddedWhoseIdSortsFirst_MovesTheOtherDefsDenseIdsAndStillNamesEveryDef()
    {
        using var before = TestFolder.Create();
        using var after = TestFolder.Create();
        using var two = PackSet.Open([PackAt(before, "base", null,
            (OneFile, $"[{ADef("base:thing-b", "1")},{ADef("base:thing-c", "2")}]"))]);
        using var three = PackSet.Open([PackAt(after, "base", null,
            (OneFile, $"[{ADef("base:thing-b", "1")},{ADef("base:thing-c", "2")},{ADef("base:thing-a", "3")}]"))]);
        var withoutIt = ContentLoad.Of(two, Things.Registered(), NoValues).Database!;

        var withIt = ContentLoad.Of(three, Things.Registered(), NoValues).Database!;

        Assert.Multiple(() =>
        {
            Assert.That(SlotsOf(withoutIt, TheTwoDefsOfTheBasePack), Is.EqualTo(TheFirstTwoSlots));
            Assert.That(SlotsOf(withIt, TheTwoDefsOfTheBasePack), Is.Not.EqualTo(TheFirstTwoSlots),
                "the added def sorts before both, so their dense IDs moved");
            Assert.That(TheTwoDefsOfTheBasePack.Select(id => LabelOf(withIt, id)),
                Is.EqualTo(TheTwoDefsOfTheBasePack), "every pack:name still names the def it named");
        });
    }

    // A def is read by its slot inside a tick, where a collection is a hitch (design section 9), so reading
    // one allocates nothing - for every field kind a def type can hold: a whole number, a Fixed64, a truth,
    // text, a reference, an element of a list and a field of a nested record, all of them folded by
    // FoldedFields below, which reads each def by its slot and again by the reference a field holds. Exact
    // rather than timed, and at three defs rather than the bench's 20,000: what a read allocates does not
    // change with the count (goal.md, *Lookup with no allocation*).
    [Test]
    public void Get_EveryFieldKindOfEveryDefBySlotAndByReferenceAfterWarmUp_AllocatesNothing()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;
        var folded = 0L;

        // The reads run on this thread alone, so this thread's count is every byte they allocated.
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => folded = FoldedFields(database));

        Assert.That(allocated, Is.Zero);

        // Proof the measured reads really ran and were not elided: the fold leaves the method.
        Assert.That(folded, Is.Not.Zero);
    }

    // Resolving a pack:name happens while content loads and never on a read path (goal.md, *Lookup with no
    // allocation*). The index is the one place a def's name lives in the database - the slot array holds the
    // records alone - so a read that never reaches the index compares no text and hashes no name, whatever
    // the machine or the measurement. The code of the two methods is read for the index's field: a field
    // whose token the method's body does not carry is never loaded by it, and TryGetSlot is the control that
    // says this check can tell the two apart.
    [Test]
    public void Get_TheCodeThatReadsADefByItsSlot_NeverReachesThePackNameIndex()
    {
        using var assembly = new PEReader(
            File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Economicon.Content.dll")));
        var metadata = assembly.GetMetadataReader();
        var database = TheDatabasesType(metadata);

        Assert.Multiple(() =>
        {
            Assert.That(Loads(assembly, metadata, database, nameof(DefDatabase.Get)), Is.False,
                "reading a def by its slot never looks at the pack:name index");
            Assert.That(Loads(assembly, metadata, database, nameof(DefDatabase.TryGetSlot)), Is.True,
                "the control: looking a def up by its name does");
        });
    }

    // The table a snapshot carries maps the dense integers a world's bytes use back to pack:name (design
    // sections 4.3 and 6). Content's own entries are the database's slots: this is the one place the slot a
    // def got is written down as a name, so a save made with one pack list can be read with another.
    [Test]
    public void FillContentSection_ALoadOfTwoPacks_MapsEveryDefsSlotToItsNameAndBack()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;

        var content = ContentSectionOf(database);

        TestContext.Out.WriteLine(string.Join(", ", NamesByDenseId(content)));
        Assert.Multiple(() =>
        {
            Assert.That(content.Count, Is.EqualTo(database.Count), "exactly the loaded defs and no other content");
            Assert.That(NamesByDenseId(content), Is.EqualTo(TheBasePacksDefsThenTheMods),
                "in dense-ID order, which is slot order");
            Assert.That(DenseIdsOf(content), Is.EqualTo(TheFirstThreeSlots));
            Assert.That(RoundTripped(content), Is.EqualTo(TheFirstThreeSlots),
                "dense ID to pack:name to dense ID gives back the same ID");
        });
    }

    // The store entries of a snapshot's table are written by the snapshot itself (Economicon.Persistence,
    // WorldSnapshot), and the content entries by the database into that same builder. Filling content must
    // leave every entry that is not content exactly as the caller added it.
    [Test]
    public void FillContentSection_ABuilderThatAlreadyHoldsAStore_LeavesTheEntriesThatAreNotContentAsTheyWere()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;
        var ids = new IdTableBuilder().Add(IdTable.StoreSection, 0, AStore);

        database.FillContentSection(ids);

        var table = ids.Build();
        Assert.Multiple(() =>
        {
            Assert.That(table.SectionCount, Is.EqualTo(2), "the store section the caller filled, and content");
            Assert.That(table.TryGetSection(IdTable.StoreSection, out var stores), Is.True);
            Assert.That(stores!.Count, Is.EqualTo(1));
            Assert.That(stores.NameAt(0), Is.EqualTo(AStore));
            Assert.That(NamesByDenseId(SectionOf(table)), Is.EqualTo(TheBasePacksDefsThenTheMods));
        });
    }

    // The database hands its entries to a builder and keeps nothing of the table: a table that was built
    // cannot change afterwards, whatever the builder it came from is filled with next.
    [Test]
    public void FillContentSection_ABuilderFilledFurtherAfterItsTableWasBuilt_LeavesTheBuiltTableAsItWas()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var database = ContentLoad.Of(packs, Things.Registered(), NoValues).Database!;
        var ids = new IdTableBuilder();
        database.FillContentSection(ids);
        var table = ids.Build();

        ids.Add(IdTable.StoreSection, 0, AStore);

        Assert.Multiple(() =>
        {
            Assert.That(table.SectionCount, Is.EqualTo(1), "content alone, as it was built");
            Assert.That(NamesByDenseId(SectionOf(table)), Is.EqualTo(TheBasePacksDefsThenTheMods));
            Assert.That(ids.Build().SectionCount, Is.EqualTo(2), "the control: the builder itself did take it");
        });
    }

    // Ordinal comparisons throughout, so the table holds the same entries under a culture whose own letter
    // order differs - and the same packs loaded twice give an equal table, as a save read on another machine
    // needs them to.
    [Test]
    public void FillContentSection_TheSamePacksLoadedTwiceAndUnderATurkishCulture_GivesAnEqualTable()
    {
        using var folder = TestFolder.Create();
        using var packs = TwoPacks(folder);
        var folded = FoldedIds(ContentLoad.Of(packs, Things.Registered(), NoValues).Database!);

        var again = FoldedIds(ContentLoad.Of(packs, Things.Registered(), NoValues).Database!);
        using var turkish = new WhileTheCultureIs(new CultureInfo("tr-TR"));

        Assert.Multiple(() =>
        {
            Assert.That(again, Is.EqualTo(folded), "the same packs, a second run");
            Assert.That(FoldedIds(ContentLoad.Of(packs, Things.Registered(), NoValues).Database!),
                Is.EqualTo(folded), "and under a Turkish culture");
        });
    }

    /// <summary>The content section of a table filled by this database alone.</summary>
    private static IdTableSection ContentSectionOf(DefDatabase database)
    {
        var ids = new IdTableBuilder();
        database.FillContentSection(ids);
        return SectionOf(ids.Build());
    }

    private static IdTableSection SectionOf(IdTable table)
    {
        Assert.That(table.TryGetSection(IdTable.ContentSection, out var content), Is.True, "no content section");
        return content!;
    }

    private static string[] NamesByDenseId(IdTableSection content) =>
        [.. Enumerable.Range(0, content.Count).Select(entry => content.NameAt(entry).ToString())];

    private static int[] DenseIdsOf(IdTableSection content) =>
        [.. Enumerable.Range(0, content.Count).Select(content.DenseIdAt)];

    /// <summary>Each entry's dense ID looked up again by the name that entry maps it to.</summary>
    private static int[] RoundTripped(IdTableSection content) =>
        [.. Enumerable.Range(0, content.Count).Select(entry => DenseIdOf(content, content.NameAt(entry)))];

    private static int DenseIdOf(IdTableSection content, NamespacedId name)
    {
        Assert.That(content.TryGetDenseId(name, out var denseId), Is.True, name.ToString());
        return denseId;
    }

    /// <summary>
    /// The whole content section folded into one number, so two runs are compared as a table and not entry
    /// by entry: each entry's dense ID with the name it maps to.
    /// </summary>
    private static long FoldedIds(DefDatabase database)
    {
        var content = ContentSectionOf(database);
        var folded = (long)content.Count;
        for (var entry = 0; entry < content.Count; entry++)
        {
            folded = Mixed(folded, content.DenseIdAt(entry));
            folded = Mixed(folded, (long)content.NameAt(entry).Key);
        }

        return folded;
    }

    private static TypeDefinition TheDatabasesType(MetadataReader metadata) => metadata.TypeDefinitions
        .Select(metadata.GetTypeDefinition)
        .Single(type => string.Equals(metadata.GetString(type.Name), nameof(DefDatabase), StringComparison.Ordinal));

    // Whether any method of that name loads the index's field: the four bytes of the field's token, as the
    // instruction that loads a field carries them, anywhere in the method's body. A token the body does not
    // hold cannot be loaded by it, which is the direction this test asserts in. Every overload of the name
    // is read, so a second way to read a def by its slot cannot slip past this check.
    private static bool Loads(
        PEReader assembly, MetadataReader metadata, TypeDefinition database, string method)
    {
        var field = database.GetFields().Single(each => string.Equals(
            metadata.GetString(metadata.GetFieldDefinition(each).Name), TheIndexsField, StringComparison.Ordinal));
        var token = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(token, MetadataTokens.GetToken(field));

        return database.GetMethods()
            .Select(metadata.GetMethodDefinition)
            .Where(each => string.Equals(metadata.GetString(each.Name), method, StringComparison.Ordinal))
            .Select(each => assembly.GetMethodBody(each.RelativeVirtualAddress).GetILBytes()!)
            .Any(code => code.AsSpan().IndexOf(token) >= 0);
    }

    /// <summary>The def type these tests load carries no rule, so the values a rule may name play no part.</summary>
    private static RuleValueCatalogue NoValues => new([]);

    private static IEnumerable<string> NamesOf(MemberInfo[] members) => members
        .Where(member => member is not MethodInfo { IsSpecialName: true })
        .Select(member => member.Name);

    /// <summary>
    /// A base pack of two defs and a mod that loads after it - its pack ID sorts first, but it depends on the
    /// base pack - whose def's ID sorts before both of the base pack's. Under the chosen order its slot is
    /// still the last of the three, which no order over the def IDs alone would give.
    /// </summary>
    private static PackSet TwoPacks(TestFolder folder)
    {
        var basePack = PackAt(folder, "base", null,
            (OneFile, $"[{ADef("base:thing-c", "2")},{ADef("base:thing-b", "1")}]"));
        var mod = PackAt(folder, "amod", "base", (OneFile, $"[{ADef("amod:thing-a", "3")}]"));
        return PackSet.Open([mod, basePack]);
    }

    private static PackSet OnePackOf(TestFolder folder, string id, string otherId) =>
        PackSet.Open([PackAt(folder, "base", null, (OneFile, $"[{ADef(id, "1")},{ADef(otherId, "2")}]"))]);

    private static PackSet PackOfTwoFiles(TestFolder folder, string inOneFile, string inTheOther) =>
        PackSet.Open([PackAt(folder, "base", null,
            (OneFile, $"[{ADef(inOneFile, "1")}]"),
            (AnotherFile, $"[{ADef(inTheOther, "2")}]"))]);

    private static string PackAt(
        TestFolder folder, string name, string? dependency, params (string Path, string Text)[] files)
    {
        folder.Write($"{name}/{PackManifest.FileName}", Manifest(name, dependency));
        foreach (var file in files)
        {
            folder.Write($"{name}/{file.Path}", file.Text);
        }

        return folder.PathOf(name);
    }

    private static string Manifest(string name, string? dependency) => $$"""
        {
          "id": "{{name}}",
          "version": "1.0.0",
          "gameVersions": "(,)",
          "dependencies": [{{(dependency is null ? string.Empty : $"\"{dependency}\"")}}]
        }
        """;

    /// <summary>One def of the test def type, labelled with its own ID so a slot's def can be named.</summary>
    private static string ADef(string id, string count) => $$"""
        {
          "type": "sample:thing",
          "id": "{{id}}",
          "count": {{count}},
          "rate": 0.5,
          "enabled": true,
          "label": "{{id}}",
          "needs": "{{id}}",
          "steps": [1, 2],
          "part": { "weight": 0.25, "limit": 4 }
        }
        """;

    private static void Faulting(ImmutableArray<BoundDef> defs, ICollection<ContentError> faults) =>
        faults.Add(new ContentError(
            ContentErrorKind.MissingField, ContentStage.Binding,
            new ContentLocation("base", OneFile, 1, 1), "the stand-in stage says so"));

    private static int[] SlotsOf(DefDatabase database, string[] ids) => [.. ids.Select(id => SlotOf(database, id))];

    private static int SlotOf(DefDatabase database, string id)
    {
        Assert.That(database.TryGetSlot(new NamespacedId(id), out var slot), Is.True, id);
        return slot;
    }

    private static string LabelOf(DefDatabase database, string id) =>
        database.Get<ThingDef>(SlotOf(database, id)).Label;

    private static string[] LabelsBySlot(DefDatabase database) =>
        [.. Enumerable.Range(0, database.Count).Select(slot => database.Get<ThingDef>(slot).Label)];

    /// <summary>
    /// Every slot of the database folded into one number, so two loads are compared as a whole and not def
    /// by def. The IDs are folded in with their slots: a run that gave the same slots to other defs reads
    /// differently.
    /// </summary>
    private static long FoldedSlots(DefDatabase database)
    {
        var folded = (long)database.Count;
        for (var slot = 0; slot < database.Count; slot++)
        {
            folded = Mixed(folded, slot);
            folded = Mixed(folded, (long)new NamespacedId(database.Get<ThingDef>(slot).Label).Key);
        }

        return folded;
    }

    /// <summary>
    /// Every field of every def of the database folded into one number, slot by slot, read both ways a def
    /// is read: by its slot, and by the reference another def's field holds, which carries that same slot.
    /// </summary>
    private static long FoldedFields(DefDatabase database)
    {
        var folded = (long)database.Count;
        for (var slot = 0; slot < database.Count; slot++)
        {
            var def = database.Get<ThingDef>(slot);
            folded = Mixed(folded, Folded(def));
            folded = Mixed(folded, Folded(database.Get<ThingDef>(def.Needs)));
        }

        return folded;
    }

    private static long Folded(ThingDef def)
    {
        var folded = def.Count;
        folded = Mixed(folded, def.Rate.Raw);
        folded = Mixed(folded, def.Enabled ? 1 : 0);
        // The text letter by letter and the list by its own index: a fold that allocates nothing, so the
        // allocation test below can read every field of every def through this very helper.
        for (var letter = 0; letter < def.Label.Length; letter++)
        {
            folded = Mixed(folded, def.Label[letter]);
        }

        folded = Mixed(folded, def.Needs.DenseId);
        for (var step = 0; step < def.Steps.Count; step++)
        {
            folded = Mixed(folded, def.Steps[step]);
        }

        folded = Mixed(folded, def.Part.Weight.Raw);
        return Mixed(folded, def.Part.Limit);
    }

    private static long Mixed(long folded, long value) => unchecked((folded * 1000003) + value);

    /// <summary>
    /// One holder of the database, standing in for the worlds that hold it in m3-world-content: it is handed
    /// the one database and reads from it, and there is nothing for it to hand back.
    /// </summary>
    private sealed class Holder(DefDatabase database)
    {
        public DefDatabase Database { get; } = database;

        public string LabelOfTheFirst() => Database.Get<ThingDef>(0).Label;
    }
}
