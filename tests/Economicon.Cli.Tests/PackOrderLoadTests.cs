// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The load `engine:pack-order` measures: the 200 folder packs it keeps in one folder of the machine, written
/// once and read by every pass after that, and the tick that reads and orders them through the one call a
/// game makes.
/// </summary>
// Writing 200 folder packs is a fifth of a second on a quiet machine and over a second on the owner's while
// he plays, which is a fast test's whole budget, so the fixture is in the slow tier where a nested gate run
// of its own found it (.claude/rules/tests.md; progress.md, T10).
[Category("Slow")]
public class PackOrderLoadTests
{
    // One load for every test that only reads what it wrote: writing 200 packs is a fifth of a second, which
    // is a fast test's whole budget spent several times over for the same bytes.
    private PackOrderLoad _load = null!;
    private string _shared = null!;

    // A folder for the one test that runs in it, kept apart from the shared one so a test that breaks a
    // fixture breaks nothing else. Nothing is on the disk until a load writes it.
    private string _own = null!;

    [OneTimeSetUp]
    public void WriteThePacks()
    {
        _shared = OwnFolder();
        _load = new PackOrderLoad(_shared);
    }

    [OneTimeTearDown]
    public void RemoveThePacks() => Remove(_shared);

    [SetUp]
    public void NameAFolderOfItsOwn() => _own = OwnFolder();

    [TearDown]
    public void RemoveThatFolder() => Remove(_own);

    [Test]
    public void Constructor_TheLoad_HoldsTwoHundredFolderPacksWithAManifestEach()
    {
        Assert.That(_load.Sources, Has.Exactly(PackOrderLoad.Packs).Items);
        Assert.That(
            _load.Sources.Where(static source =>
                !File.Exists(Path.Combine(source, PackManifest.FileName))),
            Is.Empty);
    }

    // The load exists to be read through the public loading API, so what it wrote has to load without a
    // fault: a benchmark of a faulted set would measure the fault path and say nothing about ordering.
    [Test]
    public void Open_TheLoadsPacks_ReadAndOrderWithNoFault()
    {
        using var set = PackSet.Open(_load.Sources);

        Assert.That(set.Errors, Is.Empty);
        Assert.That(set.Packs, Has.Exactly(PackOrderLoad.Packs).Items);
    }

    // Every pack past the first three declares three it needs, and each of those came before it, so the load
    // order is a real dependency order and not 200 packs nothing relates (goal.md, *Performance*).
    [Test]
    public void Open_EveryPackPastTheFirstThree_NeedsThreePacksThatComeBeforeIt()
    {
        using var set = PackSet.Open(_load.Sources);

        var places = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var place = 0; place < set.Packs.Length; place++)
        {
            places[set.Packs[place].Manifest.Id] = place;
        }

        Assert.That(
            set.Packs.SelectMany(static ordered =>
                ordered.Manifest.Dependencies.Select(need => (Pack: ordered.Manifest.Id, need.Id)))
                .Where(pair => places[pair.Id] > places[pair.Pack]),
            Is.Empty);
        Assert.That(
            set.Packs.Count(static ordered =>
                ordered.Manifest.Dependencies.Length == PackOrderLoad.DependenciesPerPack),
            Is.EqualTo(PackOrderLoad.Packs - PackOrderLoad.DependenciesPerPack));
    }

    // Both reasons a pack sits where it does are reached: the packs nothing drew as a dependency are placed
    // by the ID tie-break, and the rest follow what they need (T7).
    [Test]
    public void Open_TheLoadsPacks_AreOrderedByBothDependenciesAndTheIdTieBreak()
    {
        using var set = PackSet.Open(_load.Sources);

        Assert.That(
            set.Packs.Select(static ordered => ordered.Reason),
            Has.Some.EqualTo(PackOrderReason.FollowsDependency)
                .And.Some.EqualTo(PackOrderReason.IdTieBreak));
    }

    [Test]
    public void RunTick_TwoTicksOfTheLoad_OrderEveryPackTwice()
    {
        var load = new PackOrderLoad(_own);

        load.RunTick();
        load.RunTick();

        Assert.That(load.PacksOrdered, Is.EqualTo(2 * PackOrderLoad.Packs));
    }

    // The machine's one bench fixture, under a name that does not change from run to run: a pass reads packs
    // an earlier pass left on the disk, as a player's game reads mods that have sat in his mod folder for
    // weeks, and the owner can keep his virus scanner out of that one folder (questions.md, Q2).
    [Test]
    public void Folder_TheLoadEveryPassMeasures_IsOneFixedFolderUnderTheMachinesTemporaryFolder()
    {
        var measured = new PackOrderLoad();

        Assert.That(
            measured.Folder,
            Is.EqualTo(Path.Combine(Path.GetTempPath(), "economicon-bench-pack-order")));
    }

    [Test]
    public void Constructor_WithNoPacksOnDisk_WritesThemAndSaysItDid()
    {
        var load = new PackOrderLoad(_own);

        Assert.That(load.WrotePacks, Is.True);
        Assert.That(
            load.Sources.Where(static source => !File.Exists(Path.Combine(source, PackManifest.FileName))),
            Is.Empty);
    }

    // What the fixture is for: the second load reads the files the first wrote rather than writing them
    // again, so the packs a pass measures have been on the disk since the pass before it.
    [Test]
    public void Constructor_WithThePacksAlreadyOnDisk_ReusesThemWithoutWritingAgain()
    {
        var manifest = Path.Combine(new PackOrderLoad(_own).Sources[0], PackManifest.FileName);
        var written = File.GetLastWriteTimeUtc(manifest);

        var again = new PackOrderLoad(_own);

        Assert.That(again.WrotePacks, Is.False);
        Assert.That(File.GetLastWriteTimeUtc(manifest), Is.EqualTo(written));
    }

    [Test]
    public void Constructor_WithAManifestChanged_WritesThePacksAgain()
    {
        var first = new PackOrderLoad(_own);
        var manifest = Path.Combine(first.Sources[0], PackManifest.FileName);
        var bytes = File.ReadAllBytes(manifest);
        File.WriteAllText(manifest, "{}");

        var again = new PackOrderLoad(_own);

        Assert.That(again.WrotePacks, Is.True);
        Assert.That(File.ReadAllBytes(manifest), Is.EqualTo(bytes));
    }

    [Test]
    public void Constructor_WithAFileNoPackFolderShouldHold_WritesThePacksAgain()
    {
        var first = new PackOrderLoad(_own);
        File.WriteAllText(Path.Combine(first.Sources[0], "notes.txt"), "stray");

        var again = new PackOrderLoad(_own);

        Assert.That(again.WrotePacks, Is.True);
        Assert.That(Directory.GetFiles(first.Sources[0]), Has.Exactly(1).Items);
    }

    [Test]
    public void Constructor_WithAFileBesideThePackFolders_WritesThePacksAgain()
    {
        _ = new PackOrderLoad(_own);
        File.WriteAllText(Path.Combine(_own, "notes.txt"), "stray");

        var again = new PackOrderLoad(_own);

        Assert.That(again.WrotePacks, Is.True);
        Assert.That(Directory.GetFiles(_own), Is.Empty);
    }

    [Test]
    public void Constructor_WithAPackFolderRemoved_WritesThePacksAgain()
    {
        var first = new PackOrderLoad(_own);
        Directory.Delete(first.Sources[^1], recursive: true);

        var again = new PackOrderLoad(_own);

        Assert.That(again.WrotePacks, Is.True);
        Assert.That(Directory.GetDirectories(_own), Has.Exactly(PackOrderLoad.Packs).Items);
    }

    // A recursive delete cannot be undone, so the load refuses a folder that is not one of its own
    // (CLAUDE.md, on deleting files): writing the fixture removes whatever is at that path first.
    [Test]
    [TestCase(
        "economicon-something-else",
        TestName = "Constructor_WithAFolderThatIsNotTheBenchsOwn_IsRefused(another folder)")]
    [TestCase(
        "economicon-bench-pack-order/../..",
        TestName = "Constructor_WithAFolderThatIsNotTheBenchsOwn_IsRefused(climbing back out of it)")]
    public void Constructor_WithAFolderThatIsNotTheBenchsOwn_IsRefused(string relativePath)
    {
        var elsewhere = Path.Combine(Path.GetTempPath(), relativePath);

        Assert.That(
            () => new PackOrderLoad(elsewhere),
            Throws.ArgumentException.With.Message.Contains(elsewhere));
    }

    // A pass that had to write its packs measured the files going down as much as the load reading them, so
    // the report says which kind of pass it was and a reader never takes the wrong number for the load's.
    [Test]
    public void Produced_AfterATickOfAFixtureThatHadToBeWritten_SaysThePacksWereWritten()
    {
        var load = new PackOrderLoad(_own);

        load.RunTick();

        Assert.That(
            load.Produced,
            Is.EqualTo($"{PackOrderLoad.Packs} packs ordered, packs written by this pass"));
    }

    [Test]
    public void Produced_AfterATickOfAFixtureThatWasAlreadyThere_NamesOnlyThePacksOrdered()
    {
        _ = new PackOrderLoad(_own);
        var load = new PackOrderLoad(_own);

        load.RunTick();

        Assert.That(load.Produced, Is.EqualTo($"{PackOrderLoad.Packs} packs ordered"));
    }

    // A folder of the test's own, so nothing here writes over the fixture a measurement on this machine
    // reads: a pass that found its packs written seconds earlier measures the virus scanner reading them.
    private static string OwnFolder() =>
        Path.Combine(Path.GetTempPath(), $"economicon-bench-pack-order-tests-{Guid.NewGuid():N}");

    private static void Remove(string folder)
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
