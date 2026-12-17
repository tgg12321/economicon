// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The load `engine:content-read` measures: the one pack of 20,000 defs of four types it keeps in a folder of
/// the machine, written once and read by every pass after that, and the tick that reads, binds and validates
/// them through the one call a game makes to load its content.
/// </summary>
// Writing and reading a pack of 20,000 defs is well past a fast test's 1 s budget on the owner's PC while he
// plays, as pack-order's 200 packs are (.claude/rules/tests.md).
[Category("Slow")]
public class ContentReadLoadTests
{
    /// <summary>
    /// What one read of the load's 20,000 defs allocates: 162,958,488 bytes on the owner's PC, against the
    /// 176,838,680 it allocated before the read's collections were sized from the file it reads
    /// (progress.md, T13). Allocation is exact and the same on every run, so this is a bound with two
    /// megabytes of room and not a tolerance.
    /// </summary>
    private const long BytesAReadOfTheShapeAllocates = 165_000_000;

    // One load for every test that only reads what it wrote: writing 20,000 defs costs more than a fast
    // test's whole budget, and the same bytes serve every one of those tests.
    private ContentReadLoad _load = null!;
    private string _shared = null!;

    // A folder for the tests that write in one, kept apart from the shared one so a test that breaks a
    // fixture breaks nothing else. Nothing is on the disk until a load writes it.
    private string _own = null!;

    [OneTimeSetUp]
    public void WriteThePack()
    {
        _shared = OwnFolder();
        _load = new ContentReadLoad(_shared);
    }

    [OneTimeTearDown]
    public void RemoveThePack() => Remove(_shared);

    [SetUp]
    public void NameAFolderOfItsOwn() => _own = OwnFolder();

    [TearDown]
    public void RemoveThatFolder() => Remove(_own);

    // The shape goal.md states for the scenario: 20,000 defs of 4 types in one pack, 10 fields and 2
    // references each (goal.md, *Performance*). A def type that lost a field or a reference would measure
    // less work than the budget was set for.
    [Test]
    public void Defs_TheLoadsShape_IsTwentyThousandDefsOfFourTypesInOnePack()
    {
        Assert.That(ContentReadLoad.Defs, Is.EqualTo(20_000));
        Assert.That(ContentReadLoad.DefTypes, Is.EqualTo(4));
        Assert.That(ContentReadLoad.DefsPerType, Is.EqualTo(5_000));
        Assert.That(_load.Sources, Has.Exactly(1).Items);
    }

    // Read off the fields the compiler wrote metadata for, which is what the binder itself binds, so a field
    // added to or taken from one of the four records fails here rather than quietly changing what the budget
    // was measured against.
    [Test]
    [TestCase(typeof(ContentReadThing))]
    [TestCase(typeof(ContentReadGroup))]
    [TestCase(typeof(ContentReadPart))]
    [TestCase(typeof(ContentReadSpan))]
    public void DefTypes_EachOfTheLoadsFourRecords_HasTenFieldsOfWhichTwoAreReferences(Type record)
    {
        var fields = ContentReadDefs.Default.GetTypeInfo(record)!.Properties;

        Assert.That(fields, Has.Exactly(ContentReadLoad.FieldsPerDef).Items);
        Assert.That(
            fields.Count(field => field.PropertyType == typeof(ContentRef)),
            Is.EqualTo(ContentReadLoad.ReferencesPerDef));
    }

    // The load exists to be read through the public loading API, so what it wrote has to load without a
    // fault: a benchmark of a faulted set would measure the fault path and say nothing about binding.
    [Test]
    public void Load_TheLoadsPack_BindsEveryDefWithNoFault()
    {
        using var packs = PackSet.Open(_load.Sources);

        var load = ContentLoad.Of(packs, ModuleDefTypes.Of(new ContentReadModule()), new RuleValueCatalogue([]));

        Assert.That(load.Errors, Is.Empty);
        Assert.That(load.Defs, Has.Exactly(ContentReadLoad.Defs).Items);
    }

    // Every supported field kind is written by the pack, so the budget covers the whole binder and not the
    // handful of kinds one def type happens to use (goal.md, *Done when*, "Def-type registry").
    [Test]
    public void Load_TheLoadsPack_BindsAValueOfEverySupportedFieldKind()
    {
        using var packs = PackSet.Open(_load.Sources);
        var load = ContentLoad.Of(packs, ModuleDefTypes.Of(new ContentReadModule()), new RuleValueCatalogue([]));

        var thing = (ContentReadThing)load.Defs.First(def => def.Value is ContentReadThing).Value;
        var group = (ContentReadGroup)load.Defs.First(def => def.Value is ContentReadGroup).Value;
        var database = load.Database!;
        var ids = new IdTableBuilder();
        database.FillContentSection(ids);
        ids.Build().TryGetSection(IdTable.ContentSection, out var content);
        var named = content!.TryGetName(thing.Needs.DenseId, out var target);

        Assert.That(thing.Count, Is.Not.Zero);

        // A reference is bound to the target's dense ID, so the kind is only measured if that ID really
        // names a def of the pack: the scenario's own records refer to a def of their own type.
        Assert.That(named, Is.True);
        Assert.That(target.ToString(), Does.StartWith("contentread:thing-"));
        Assert.That(database.Get<ContentReadThing>(thing.Needs).Needs.HasContent, Is.True);
        Assert.That(thing.Steps, Is.Not.Empty);
        Assert.That(thing.Labels, Is.Not.Empty);
        Assert.That(thing.Measure.Limit, Is.Not.Zero);
        Assert.That(thing.Note, Is.Not.Null);
        Assert.That(group.Rates, Is.Not.Empty);
        Assert.That(group.Flags, Is.Not.Empty);
        Assert.That(group.Measures, Is.Not.Empty);
    }

    [Test]
    public void RunTick_TwoTicksOfTheLoad_BindEveryDefTwice()
    {
        var load = new ContentReadLoad(_own);

        load.RunTick();
        load.RunTick();

        Assert.That(load.DefsBound, Is.EqualTo(2L * ContentReadLoad.Defs));
    }

    // The machine's one bench fixture, under a name that does not change from run to run: a pass reads a
    // pack an earlier pass left on the disk, as a player's game reads content that has sat in his folders
    // for weeks (PackOrderLoad; work/m3-content-packs/questions.md, Q2).
    [Test]
    public void Folder_TheLoadEveryPassMeasures_IsOneFixedFolderUnderTheMachinesTemporaryFolder()
    {
        var measured = new ContentReadLoad();

        Assert.That(
            measured.Folder,
            Is.EqualTo(Path.Combine(Path.GetTempPath(), "economicon-bench-content-read")));
    }

    [Test]
    public void Constructor_WithNoPackOnDisk_WritesItAndSaysItDid()
    {
        var load = new ContentReadLoad(_own);

        Assert.That(load.WrotePack, Is.True);
        Assert.That(File.Exists(Path.Combine(load.Sources[0], PackManifest.FileName)), Is.True);
        Assert.That(
            Directory.GetFiles(Path.Combine(load.Sources[0], "defs")),
            Has.Exactly(ContentReadLoad.DefTypes).Items);
    }

    // What the fixture is for: the second load reads the files the first wrote rather than writing them
    // again, so the pack a pass measures has been on the disk since the pass before it. It is also what says
    // the generation is deterministic: the same seed wrote the same bytes, or the check below would not hold.
    [Test]
    public void Constructor_WithThePackAlreadyOnDisk_ReusesItWithoutWritingAgain()
    {
        var first = new ContentReadLoad(_own);
        var written = File.GetLastWriteTimeUtc(Path.Combine(first.Sources[0], PackManifest.FileName));

        var again = new ContentReadLoad(_own);

        Assert.That(again.WrotePack, Is.False);
        Assert.That(
            File.GetLastWriteTimeUtc(Path.Combine(again.Sources[0], PackManifest.FileName)),
            Is.EqualTo(written));
    }

    [Test]
    public void Constructor_WithADefFileChanged_WritesThePackAgain()
    {
        var first = new ContentReadLoad(_own);
        var path = Directory.GetFiles(Path.Combine(first.Sources[0], "defs"))[0];
        var bytes = File.ReadAllBytes(path);
        File.WriteAllText(path, "[]");

        var again = new ContentReadLoad(_own);

        Assert.That(again.WrotePack, Is.True);
        Assert.That(File.ReadAllBytes(path), Is.EqualTo(bytes));
    }

    [Test]
    public void Constructor_WithAFileThePackShouldNotHold_WritesThePackAgain()
    {
        var first = new ContentReadLoad(_own);
        File.WriteAllText(Path.Combine(first.Sources[0], "stray.txt"), "stray");

        var again = new ContentReadLoad(_own);

        Assert.That(again.WrotePack, Is.True);
        Assert.That(Directory.GetFiles(again.Sources[0]), Has.Exactly(1).Items);
    }

    // A recursive delete cannot be undone, so the load refuses a folder that is not one of its own
    // (CLAUDE.md, on deleting files): writing the fixture removes whatever is at that path first.
    [Test]
    [TestCase(
        "economicon-something-else",
        TestName = "Constructor_WithAFolderThatIsNotTheBenchsOwn_IsRefused(another folder)")]
    [TestCase(
        "economicon-bench-content-read/../..",
        TestName = "Constructor_WithAFolderThatIsNotTheBenchsOwn_IsRefused(climbing back out of it)")]
    public void Constructor_WithAFolderThatIsNotTheBenchsOwn_IsRefused(string relativePath)
    {
        var elsewhere = Path.Combine(Path.GetTempPath(), relativePath);

        Assert.That(
            () => new ContentReadLoad(elsewhere),
            Throws.ArgumentException.With.Message.Contains(elsewhere));
    }

    // A pass that had to write its pack measured the files going down as much as the load reading them, so
    // the report says which kind of pass it was and a reader never takes the wrong number for the load's.
    [Test]
    public void Produced_AfterATickOfAFixtureThatHadToBeWritten_SaysThePackWasWritten()
    {
        var load = new ContentReadLoad(_own);

        load.RunTick();

        Assert.That(
            load.Produced,
            Is.EqualTo($"{ContentReadLoad.Defs} defs bound, pack written by this pass"));
    }

    [Test]
    public void Produced_AfterATickOfAFixtureThatWasAlreadyThere_NamesOnlyTheDefsBound()
    {
        _ = new ContentReadLoad(_own);
        var load = new ContentReadLoad(_own);

        load.RunTick();

        Assert.That(load.Produced, Is.EqualTo($"{ContentReadLoad.Defs} defs bound"));
    }

    // The bug this catches is a collection of the read growing by doubling instead of being sized from the
    // defs of the file it is reading: every doubling above about 1,200 defs allocates on the large object
    // heap, and a large object heap allocation is what turns a collection into a full blocking gen2 pass.
    // The scenario's median sits within a tenth of its budget, so a tenth more bytes a read is the
    // difference between a pass and a failure (progress.md, T13).
    [Test]
    public void RunTick_AReadOfTheLoadsShape_AllocatesNoMoreThanTheBytesItWasMeasuredAt()
    {
        var load = new ContentReadLoad(_shared);
        load.RunTick();
        load.RunTick();

        var before = GC.GetAllocatedBytesForCurrentThread();
        load.RunTick();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(
            allocated,
            Is.LessThanOrEqualTo(BytesAReadOfTheShapeAllocates),
            FormattableString.Invariant(
                $"a read of {ContentReadLoad.Defs} defs allocated {allocated} bytes, against the {BytesAReadOfTheShapeAllocates} it was measured at"));
    }

    // A folder of the test's own, so nothing here writes over the fixture a measurement on this machine
    // reads: a pass that found its pack written seconds earlier measures the virus scanner reading it.
    private static string OwnFolder() =>
        Path.Combine(Path.GetTempPath(), $"economicon-bench-content-read-tests-{Guid.NewGuid():N}");

    private static void Remove(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
