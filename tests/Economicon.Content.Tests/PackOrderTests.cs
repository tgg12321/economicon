// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text;
using NUnit.Framework;

namespace Economicon.Content.Tests;

/// <summary>
/// The order packs load in: every pack after the packs it depends on, ties broken by ordinal pack ID, and a
/// player-chosen order in place of the tie-break. The order is a function of the pack set alone, so the same
/// packs handed over in any order load the same way on every machine.
/// </summary>
public class PackOrderTests
{
    /// <summary>The line the first dependency of a test manifest is written on.</summary>
    private const int FirstDependencyLine = 6;

    /// <summary>The line a test manifest declares the game versions it works with on.</summary>
    private const int GameVersionsLine = 4;

    private static readonly string[] ByIdAlone = ["aaa", "mmm", "zulu"];
    private static readonly string[] AfterItsDependency = ["zulu", "aaa"];
    private static readonly string[] TheOneSixPackOrder = ["base mmm nnn yankee zulu aaa"];
    private static readonly string[] ModNeedsMissing = ["mod", "missing"];
    private static readonly string[] TheCircle = ["one", "three", "two"];
    private static readonly ImmutableArray<string> PlayersOwnOrder = ["zulu", "aaa", "mmm"];
    private static readonly string[] BaseThenMod = ["base", "mod"];
    private static readonly string[] ModNeedsBase = ["mod", "base"];
    private static readonly string[] EarlyThenLater = ["early", "later"];
    private static readonly string[] CircleThenMissing = ["aaa", "zzz"];
    private static readonly string[] TheTwoCircles = ["aaaone+aaatwo", "zzzone+zzztwo"];
    private static readonly ContentErrorKind[] TheCircleAlone = [ContentErrorKind.DependencyCycle];

    private static readonly ContentErrorKind[] TheTwoRootFaults =
        [ContentErrorKind.MissingDependency, ContentErrorKind.DependencyCycle];

    [Test]
    public void Of_PacksThatDependOnNothing_OrdersThemByOrdinalPackId()
    {
        var order = PackOrder.Of([Manifest("zulu"), Manifest("aaa"), Manifest("mmm")]);

        Assert.That(Ids(order), Is.EqualTo(ByIdAlone));
    }

    [Test]
    public void Of_APackThatDependsOnAnother_PutsItAfterThatPackWhateverTheirIdsAre()
    {
        var order = PackOrder.Of([Manifest("aaa", "zulu"), Manifest("zulu")]);

        Assert.That(Ids(order), Is.EqualTo(AfterItsDependency));
    }

    [Test]
    public void Of_TheSameSixPacksHandedOverInAllSevenHundredAndTwentyOrders_GivesOneLoadOrder()
    {
        var orders = EverySixPackOrder().Select(each => string.Join(" ", Ids(PackOrder.Of(each))));

        Assert.That(orders.Distinct(StringComparer.Ordinal), Is.EqualTo(TheOneSixPackOrder));
    }

    [Test]
    public void Of_APackWhosePlaceItsDependencyDecides_SaysItFollowsThatPack()
    {
        var order = PackOrder.Of([Manifest("aaa", "zulu"), Manifest("zulu")]);

        var last = order.Packs[^1];
        Assert.That(last.Manifest.Id, Is.EqualTo("aaa"));
        Assert.That(last.Reason, Is.EqualTo(PackOrderReason.FollowsDependency));
        Assert.That(last.Follows, Is.EqualTo("zulu"));
    }

    [Test]
    public void Of_APackNoDependencyHeldBack_SaysItsIdWonTheTieBreak()
    {
        var order = PackOrder.Of([Manifest("zulu"), Manifest("aaa"), Manifest("mmm")]);

        Assert.That(order.Packs.Select(each => each.Reason), Is.All.EqualTo(PackOrderReason.IdTieBreak));
        Assert.That(order.Packs.Select(each => each.Follows), Is.All.Empty);
    }

    [Test]
    public void Of_APackWhoseDependencyIsNotThePackJustBeforeIt_SaysItsIdWonTheTieBreak()
    {
        var order = PackOrder.Of(TheSixPacks());

        var zulu = order.Packs.Single(each => string.Equals(each.Manifest.Id, "zulu", StringComparison.Ordinal));
        Assert.That(zulu.Manifest.Dependencies.Single().Id, Is.EqualTo("base"));
        Assert.That(zulu.Reason, Is.EqualTo(PackOrderReason.IdTieBreak));
    }

    [Test]
    public void Of_TwoPacksWithAFaultEach_ReportsThemInOneOrderWhateverOrderTheyComeIn()
    {
        var one = Manifest("early", "gone");
        var other = Manifest("later", "alsogone");

        var faults = PackOrder.Of([one, other]).Errors.Select(each => each.Where.Pack);
        var reversed = PackOrder.Of([other, one]).Errors.Select(each => each.Where.Pack);

        Assert.That(faults, Is.EqualTo(EarlyThenLater).And.EqualTo(reversed));
    }

    [Test]
    public void Of_FaultsOfDifferentKinds_ReportsThemByThePackTheyAreIn()
    {
        var order = PackOrder.Of(
            [Manifest("aaa", "bbb"), Manifest("bbb", "aaa"), Manifest("zzz", "gone")]);

        Assert.That(order.Errors.Select(each => each.Where.Pack), Is.EqualTo(CircleThenMissing));
    }

    [Test]
    public void Of_APackDependingOnAPackTheSetHasNot_NamesBothAndTheLineThatAsksForIt()
    {
        var order = PackOrder.Of([Manifest("mod", "base", "missing"), Manifest("base")]);

        var fault = order.Errors.Single();
        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.MissingDependency));
        Assert.That(fault.Stage, Is.EqualTo(ContentStage.Ordering));
        Assert.That(fault.Where.Path, Is.EqualTo(PackManifest.FileName));
        Assert.That(fault.Where.Line, Is.EqualTo(FirstDependencyLine + 1));
        Assert.That(fault.Ids, Is.EqualTo(ModNeedsMissing));
    }

    [Test]
    public void Of_APackSetWithAFault_GivesNoLoadOrderAtAll()
    {
        var order = PackOrder.Of([Manifest("mod", "missing")]);

        Assert.That(order.Ok, Is.False);
        Assert.That(order.Packs, Is.Empty);
    }

    [Test]
    public void Of_APackThatDoesNotWorkWithTheGameThatIsRunning_NamesThePackItsRangeAndTheGame()
    {
        var order = PackOrder.Of([WorkingWith("old", "[1.0.0,2.0.0)")], new PackVersion(2, 1, 0));

        var fault = order.Errors.Single();
        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.GameVersionMismatch));
        Assert.That(fault.Stage, Is.EqualTo(ContentStage.Ordering));
        Assert.That(fault.Where.Line, Is.EqualTo(GameVersionsLine));
        Assert.That(fault.Ids.Single(), Is.EqualTo("old"));
        Assert.That(fault.Message, Does.Contain("[1.0.0,2.0.0)").And.Contain("2.1.0"));
    }

    [Test]
    public void Of_APackThatWorksWithTheGameThatIsRunning_IsOrderedWithoutAFault()
    {
        var order = PackOrder.Of([WorkingWith("fine", "[1.0.0,2.0.0)")], new PackVersion(1, 9, 9));

        Assert.That(order.Ok, Is.True);
    }

    [Test]
    public void Of_NoGameVersionGiven_LeavesEveryPacksGameVersionsUnchecked()
    {
        var order = PackOrder.Of([WorkingWith("old", "[1.0.0,2.0.0)")]);

        Assert.That(order.Ok, Is.True);
    }

    [Test]
    public void Of_PacksThatDependOnEachOtherInACircle_GivesOneFaultNamingEveryPackInIt()
    {
        var order = PackOrder.Of([Manifest("one", "two"), Manifest("two", "three"), Manifest("three", "one")]);

        var fault = order.Errors.Single();
        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.DependencyCycle));
        Assert.That(fault.Stage, Is.EqualTo(ContentStage.Ordering));
        Assert.That(fault.Where.Line, Is.EqualTo(FirstDependencyLine));
        Assert.That(fault.Ids, Is.EqualTo(TheCircle));
    }

    [Test]
    public void Of_TwoCirclesInOnePackSet_GivesAFaultForEachOfThem()
    {
        var order = PackOrder.Of(
        [
            Manifest("aaaone", "aaatwo"),
            Manifest("aaatwo", "aaaone"),
            Manifest("zzzone", "zzztwo"),
            Manifest("zzztwo", "zzzone"),
        ]);

        Assert.That(order.Errors.Select(each => string.Join("+", each.Ids)), Is.EqualTo(TheTwoCircles));
    }

    [Test]
    public void Of_APackThatDependsOnItself_IsACircleOfOnePack()
    {
        var order = PackOrder.Of([Manifest("alone", "alone")]);

        var fault = order.Errors.Single();
        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.DependencyCycle));
        Assert.That(fault.Ids.Single(), Is.EqualTo("alone"));
    }

    [Test]
    public void Of_APackDependingOnACircleOrOnAPackMissingOne_GetsNoFaultOfItsOwnForThat()
    {
        var order = PackOrder.Of(
        [
            Manifest("circleone", "circletwo"),
            Manifest("circletwo", "circleone"),
            Manifest("needsnothingthere", "gone"),
            Manifest("after", "circleone", "needsnothingthere"),
            Manifest("further", "after"),
        ]);

        Assert.That(Kinds(order), Is.EqualTo(TheTwoRootFaults));
        Assert.That(order.Errors.SelectMany(each => each.Ids), Has.No.Member("after"));
        Assert.That(order.Errors.SelectMany(each => each.Ids), Has.No.Member("further"));
    }

    [Test]
    public void Of_APlayerOrder_LoadsThePacksInItInPlaceOfTheIdTieBreak()
    {
        var order = PackOrder.Of([Manifest("aaa"), Manifest("mmm"), Manifest("zulu")], null, PlayersOwnOrder);

        Assert.That(Ids(order), Is.EqualTo(PlayersOwnOrder));
        Assert.That(order.Packs.Select(each => each.Reason), Is.All.EqualTo(PackOrderReason.PlayerOrder));
    }

    [Test]
    public void Of_APlayerOrderThatKeepsEveryDependency_IsTakenAsItIs()
    {
        var order = PackOrder.Of([Manifest("mod", "base"), Manifest("base")], null, ["base", "mod"]);

        Assert.That(Ids(order), Is.EqualTo(BaseThenMod));
    }

    [Test]
    public void Of_APlayerOrderPuttingAPackBeforeOneItDependsOn_NamesBothAndTheLineThatAsksForIt()
    {
        var order = PackOrder.Of([Manifest("mod", "base"), Manifest("base")], null, ["mod", "base"]);

        var fault = order.Errors.Single();
        Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.PlayerOrderBreaksDependency));
        Assert.That(fault.Stage, Is.EqualTo(ContentStage.Ordering));
        Assert.That(fault.Where.Line, Is.EqualTo(FirstDependencyLine));
        Assert.That(fault.Ids, Is.EqualTo(ModNeedsBase));
    }

    [Test]
    public void Of_APlayerOrderOverPacksInACircle_ReportsTheCircleAndNotTheOrderItForced()
    {
        var order = PackOrder.Of(
            [Manifest("one", "two"), Manifest("two", "one")],
            null,
            ["one", "two"]);

        Assert.That(Kinds(order), Is.EqualTo(TheCircleAlone));
    }

    [Test]
    public void Of_APlayerOrderNamingAPackThatIsNotThere_IsRefusedAsTheCallersMistake()
    {
        var refused = Assert.Throws<ArgumentException>(() =>
            PackOrder.Of([Manifest("base")], null, ["base", "ghost"]));

        Assert.That(refused!.Message, Does.Contain("ghost").And.Contain("not one of the packs"));
    }

    [Test]
    public void Of_APlayerOrderLeavingAPackOut_IsRefusedAsTheCallersMistake()
    {
        var refused = Assert.Throws<ArgumentException>(() =>
            PackOrder.Of([Manifest("base"), Manifest("mod")], null, ["base"]));

        Assert.That(refused!.Message, Does.Contain("mod").And.Contain("leaves out"));
    }

    [Test]
    public void Of_APlayerOrderNamingOnePackTwice_IsRefusedAsTheCallersMistake()
    {
        var refused = Assert.Throws<ArgumentException>(() =>
            PackOrder.Of([Manifest("base"), Manifest("mod")], null, ["base", "mod", "mod"]));

        Assert.That(refused!.Message, Does.Contain("mod").And.Contain("more than once"));
    }

    [Test]
    public void Of_TwoPacksClaimingOneId_IsRefusedBecauseReadingShouldHaveStoppedThem()
    {
        var refused = Assert.Throws<ArgumentException>(() =>
            PackOrder.Of([Manifest("same"), Manifest("same")]));

        Assert.That(refused!.Message, Does.Contain("same"));
    }

    private static ImmutableArray<ContentErrorKind> Kinds(PackOrder order) =>
        [.. order.Errors.Select(each => each.Kind).Distinct().Order()];

    /// <summary>A pack that depends on nothing and declares the game versions it works with.</summary>
    private static PackManifest WorkingWith(string id, string gameVersions) =>
        Written(id, gameVersions, []);

    // The six-pack set the determinism test drives: two packs with nothing to follow, three following
    // `base`, and `aaa` - which sorts first of all six - following `zulu`, which sorts last.
    private static ImmutableArray<PackManifest> TheSixPacks() =>
    [
        Manifest("aaa", "zulu"),
        Manifest("base"),
        Manifest("mmm"),
        Manifest("nnn", "base"),
        Manifest("yankee", "base"),
        Manifest("zulu", "base"),
    ];

    private static IEnumerable<ImmutableArray<PackManifest>> EverySixPackOrder() =>
        Permutations([.. TheSixPacks()]).Select(each => each.ToImmutableArray());

    private static IEnumerable<List<PackManifest>> Permutations(List<PackManifest> left)
    {
        if (left.Count == 0)
        {
            yield return [];
            yield break;
        }

        for (var i = 0; i < left.Count; i++)
        {
            var taken = left[i];
            var rest = new List<PackManifest>(left);
            rest.RemoveAt(i);
            foreach (var tail in Permutations(rest))
            {
                tail.Insert(0, taken);
                yield return tail;
            }
        }
    }

    private static ImmutableArray<string> Ids(PackOrder order) =>
        [.. order.Packs.Select(each => each.Manifest.Id)];

    /// <summary>
    /// A manifest with one dependency to a line, so that a fault about a dependency can be held to the line
    /// that dependency was written on: the first is on <see cref="FirstDependencyLine"/> and each next one a
    /// line below.
    /// </summary>
    private static PackManifest Manifest(string id, params string[] dependsOn) =>
        Written(id, "(,)", dependsOn);

    private static PackManifest Written(string id, string gameVersions, string[] dependsOn)
    {
        var deps = string.Concat(dependsOn.Select(each => $"\n    \"{each}\","));
        var text = $$"""
            {
              "id": "{{id}}",
              "version": "1.0.0",
              "gameVersions": "{{gameVersions}}",
              "dependencies": [{{deps}}
              ]
            }
            """;
        var read = PackManifest.Read(id, Encoding.UTF8.GetBytes(text));
        Assert.That(read.Error, Is.Null, $"the test's own manifest for '{id}' did not read");
        return read.Manifest!;
    }
}
