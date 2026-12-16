// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Testing;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ diff &lt;snapshot&gt; &lt;snapshot&gt;</c> lists: nothing for two snapshots of the same
/// state, and otherwise a bounded page of the differences, each naming the store, the place in it and what
/// each state holds there, behind the exit code that says which of the two answers it is.
/// </summary>
[TestFixture]
internal sealed class DiffCommandTests
{
    private const int Ok = 0;
    private const int DifferencesFound = 1;
    private const int ChunkSizeBytes = 256;
    private const int FewTicks = 4;
    private const int WidgetsInspectedATick = 8;

    /// <summary>The page a diff lists where the command line asks for no other size.</summary>
    private const int DefaultPage = 20;

    /// <summary>The lane the mod's own system does not fill, so an order down it is the one difference.</summary>
    private const int OtherLane = 1;

    /// <summary>How many crates that order sends, which is what the second state holds there.</summary>
    private const long OtherCrates = 7;

    /// <summary>The tick the order is submitted for, which the snapshotted ticks reach.</summary>
    private const long TheOrdersTick = 1;

    /// <summary>What a bay of the lighter of the two docks holds, the heavier one holding one more.</summary>
    private const long CratesABay = 2;

    /// <summary>What the emptier of two docks stands, the fuller one standing one pallet more.</summary>
    private const int OnePallet = 1;

    [Test]
    public void Diff_OfTwoSnapshotsOfTheSameState_ListsNothingAndExitsZero()
    {
        using var folder = SnapshotFolder.Create();
        var (first, second) = TwoSnapshots(folder, order: null);

        var code = TheBinary([first, second], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(Ok), error);
            Assert.That(output, Does.Contain("0 differences"));
        });
    }

    [Test]
    public void Diff_OfTwoStatesThatPartedAtOneField_NamesTheStoreThePlaceAndBothValues()
    {
        using var folder = SnapshotFolder.Create();
        var (first, second) = TwoSnapshots(folder, TheOtherLaneOrdered);

        var code = TheBinary([first, second], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(DifferencesFound), error);
            Assert.That(output, Does.Contain("1 difference"));
            Assert.That(output, Does.Contain("store testmod:desk"));
            Assert.That(output, Does.Contain("row 1"));
            Assert.That(output, Does.Contain("field 0"));
            Assert.That(output, Does.Contain("first 0 second 7"));
        });
    }

    /// <summary>
    /// What <c>--json</c> writes, field for field: the total, where the page starts, each difference with
    /// the store, the place in it, the field and what each of the two states holds there, and whether a
    /// next page follows. A tool reads this, so its shape is pinned.
    /// </summary>
    [Test]
    public void Diff_OfTwoStatesThatPartedAtOneField_WithJson_WritesThatDifferenceFieldForField()
    {
        using var folder = SnapshotFolder.Create();
        var (first, second) = TwoSnapshots(folder, TheOtherLaneOrdered);

        var code = TheBinary([first, second, "--json"], out var output, out var error);

        Assert.That(error, Is.Empty);
        Assert.That(code, Is.EqualTo(DifferencesFound));
        Assert.That(output, Does.EndWith("}\n").And.Not.Contain("\r"), output);
        Golden.Verify(output, "DiffJson");
    }

    [TestCase(false, "only in the second")]
    [TestCase(true, "only in the first")]
    public void Diff_OfAStoreOnlyOneSnapshotHolds_ListsItAsHeldByThatSideAlone(
        bool theDockFirst, string heldBy)
    {
        using var folder = SnapshotFolder.Create();
        var (without, with) = TwoSnapshotsOneWithTheDock(folder);
        string[] inOrder = theDockFirst ? [with, without] : [without, with];

        var code = TheBinary(inOrder, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(DifferencesFound), error);
            Assert.That(output, Does.Contain($"store dock:bays differs {heldBy}"));
        });
    }

    /// <summary>
    /// A difference at an entity rather than at a row of a table: what a state holds of an entity the other
    /// has not is named by the entity, which is the only name an entity's place has.
    /// </summary>
    [Test]
    public void Diff_OfTwoStatesWhereOneSpawnedAnotherEntity_NamesTheEntityRatherThanARow()
    {
        using var folder = SnapshotFolder.Create();
        var (fewer, more) = TwoSnapshotsOfDocksStandingDifferentPallets(folder);

        var code = TheBinary([fewer, more, "--json"], out var output, out var error);

        using var page = JsonDocument.Parse(output);
        var pallets = page.RootElement.GetProperty("differences").EnumerateArray()
            .Where(difference => string.Equals(
                difference.GetProperty("store").GetString(), "dock:pallet", StringComparison.Ordinal))
            .ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(DifferencesFound), error);
            Assert.That(pallets, Has.Length.EqualTo(1));
            Assert.That(pallets[0].GetProperty("entity").GetString(), Does.Contain("#"));
            Assert.That(pallets[0].TryGetProperty("row", out _), Is.False, "an entity has no row");
            Assert.That(pallets[0].GetProperty("differs").GetString(), Is.EqualTo("only in the second"));
        });
    }

    [Test]
    public void Diff_OfMoreDifferencesThanOnePageHolds_BoundsThePageAndSaysWhereTheNextStarts()
    {
        using var folder = SnapshotFolder.Create();
        var (first, second) = TwoSnapshotsOfDocksLoadedDifferently(folder);

        var code = TheBinary([first, second, "--json"], out var output, out var error);

        using var page = JsonDocument.Parse(output);
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(DifferencesFound), error);
            Assert.That(page.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(LoadingDockModule.Bays));
            Assert.That(page.RootElement.GetProperty("from").GetInt32(), Is.Zero);
            Assert.That(page.RootElement.GetProperty("differences").GetArrayLength(), Is.EqualTo(DefaultPage));
            Assert.That(page.RootElement.GetProperty("next").GetInt32(), Is.EqualTo(DefaultPage));
        });
    }

    [Test]
    public void Diff_PagedFromEachAnswersNext_ListsEveryDifferenceExactlyOnce()
    {
        using var folder = SnapshotFolder.Create();
        var (first, second) = TwoSnapshotsOfDocksLoadedDifferently(folder);

        TheBinary([first, second, "--json"], out var opening, out var error);
        TheBinary([first, second, "--json", "--from", "20"], out var rest, out _);

        var paged = TheRowsListed(opening).Concat(TheRowsListed(rest)).ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(paged, Is.EqualTo(Enumerable.Range(0, LoadingDockModule.Bays)), error);
            Assert.That(TheNextOf(rest), Is.Null, "the last page reached the end");
        });
    }

    // Every bay one page of the answer names, in the order the page lists them.
    private static int[] TheRowsListed(string json)
    {
        using var page = JsonDocument.Parse(json);
        return [.. page.RootElement.GetProperty("differences").EnumerateArray()
            .Select(difference => difference.GetProperty("row").GetInt32())];
    }

    private static int? TheNextOf(string json)
    {
        using var page = JsonDocument.Parse(json);
        var next = page.RootElement.GetProperty("next");
        return next.ValueKind == JsonValueKind.Null ? null : next.GetInt32();
    }

    // An order down the lane the mod's own system leaves alone: it lands in a tick both worlds run, and
    // the desk is the only store it touches, so that one field is the whole of what the diff has to find.
    private static void TheOtherLaneOrdered(ModWorld world) =>
        world.Dispatch(TheOrdersTick, OtherLane, OtherCrates);

    // Two snapshots of the same four ticks of the mod's world, with whatever the test ordered submitted to
    // the second one first: every other store holds the same bytes, so the differences are the test's own.
    private static (string First, string Second) TwoSnapshots(SnapshotFolder folder, Action<ModWorld>? order)
    {
        using var first = new ModWorld();
        first.Advance(FewTicks);
        using var second = new ModWorld();
        order?.Invoke(second);
        second.Advance(FewTicks);
        return (
            folder.Write("first.snapshot", first.World, ChunkSizeBytes),
            folder.Write("second.snapshot", second.World, ChunkSizeBytes));
    }

    // Two snapshots of the mod's world with the dock pack loaded beside it, each dock loaded with a
    // different number of crates: every bay of it differs, which is more than one page of a diff holds.
    private static (string First, string Second) TwoSnapshotsOfDocksLoadedDifferently(SnapshotFolder folder)
    {
        using var lighter = new ModWorld(alsoLoading: new LoadingDockModule(CratesABay));
        lighter.Advance(FewTicks);
        using var heavier = new ModWorld(alsoLoading: new LoadingDockModule(CratesABay + 1));
        heavier.Advance(FewTicks);
        return (
            folder.Write("lighter-dock.snapshot", lighter.World, ChunkSizeBytes),
            folder.Write("heavier-dock.snapshot", heavier.World, ChunkSizeBytes));
    }

    // Two snapshots of the mod's world with the dock pack loaded beside it, the second dock standing one
    // pallet more: that pallet is an entity only the second state holds.
    private static (string Fewer, string More) TwoSnapshotsOfDocksStandingDifferentPallets(
        SnapshotFolder folder)
    {
        using var fewer = new ModWorld(alsoLoading: new LoadingDockModule(CratesABay, OnePallet));
        fewer.Advance(FewTicks);
        using var more = new ModWorld(alsoLoading: new LoadingDockModule(CratesABay, OnePallet + 1));
        more.Advance(FewTicks);
        return (
            folder.Write("fewer-pallets.snapshot", fewer.World, ChunkSizeBytes),
            folder.Write("more-pallets.snapshot", more.World, ChunkSizeBytes));
    }

    // Four ticks of the mod's world snapshotted twice, the second time with the dock pack loaded beside
    // the mod: the dock's store is the one store only the second snapshot holds.
    private static (string Without, string With) TwoSnapshotsOneWithTheDock(SnapshotFolder folder)
    {
        using var alone = new ModWorld();
        alone.Advance(FewTicks);
        using var beside = new ModWorld(alsoLoading: new LoadingDockModule());
        beside.Advance(FewTicks);
        return (
            folder.Write("without-the-dock.snapshot", alone.World, ChunkSizeBytes),
            folder.Write("with-the-dock.snapshot", beside.World, ChunkSizeBytes));
    }

    private static ModuleCatalog TheModsCatalog() =>
        new(
            () => new LoadingDockModule(),
            () => new DispatchModule(),
            () => new OrdersModule(),
            () => new FloorModule(),
            () => new StockroomModule(),
            () => new InspectionModule(WidgetsInspectedATick));

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(["diff", .. args], written, problems, TimeProvider.System, TheModsCatalog());
        output = written.ToString();
        error = problems.ToString();
        return code;
    }
}
