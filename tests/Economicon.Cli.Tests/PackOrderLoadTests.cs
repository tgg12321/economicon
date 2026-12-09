// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The load `engine:pack-order` measures: the 200 folder packs it writes before timing anything, and the
/// tick that reads and orders them through the one call a game makes.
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

    [OneTimeSetUp]
    public void WriteThePacks() => _load = new PackOrderLoad();

    [OneTimeTearDown]
    public void RemoveThePacks() => _load.Dispose();

    [Test]
    public void Constructor_TheLoad_WritesTwoHundredFolderPacksWithAManifestEach()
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

    // The packs are written from a generator of its own, so two loads on any machine write the same manifests
    // and a measurement on one machine is of the same work as a measurement on another.
    [Test]
    public void Constructor_AnotherLoad_WritesTheSameManifests()
    {
        using var again = new PackOrderLoad();

        Assert.That(ManifestsOf(again), Is.EqualTo(ManifestsOf(_load)));
    }

    [Test]
    public void RunTick_TwoTicksOfTheLoad_OrderEveryPackTwice()
    {
        using var load = new PackOrderLoad();

        load.RunTick();
        load.RunTick();

        Assert.That(load.PacksOrdered, Is.EqualTo(2 * PackOrderLoad.Packs));
    }

    [Test]
    public void Dispose_TheLoad_LeavesNoPackBehind()
    {
        var load = new PackOrderLoad();
        var root = Path.GetDirectoryName(load.Sources[0])!;

        load.Dispose();

        Assert.That(Directory.Exists(root), Is.False, root);
    }

    private static ImmutableArray<string> ManifestsOf(PackOrderLoad load) =>
        [.. load.Sources.Select(static source => File.ReadAllText(Path.Combine(source, PackManifest.FileName)))];
}
