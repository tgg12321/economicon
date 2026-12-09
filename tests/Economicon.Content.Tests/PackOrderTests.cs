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
    private static readonly string[] ByIdAlone = ["aaa", "mmm", "zulu"];
    private static readonly string[] AfterItsDependency = ["zulu", "aaa"];
    private static readonly string[] TheOneSixPackOrder = ["base mmm nnn yankee zulu aaa"];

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

    // The six-pack set the determinism test drives: two packs with nothing to follow, three following
    // `base`, and `aaa` - which sorts first of all six - following `zulu`, which sorts last.
    private static IEnumerable<ImmutableArray<PackManifest>> EverySixPackOrder()
    {
        PackManifest[] six =
        [
            Manifest("aaa", "zulu"),
            Manifest("base"),
            Manifest("mmm"),
            Manifest("nnn", "base"),
            Manifest("yankee", "base"),
            Manifest("zulu", "base"),
        ];

        return Permutations([.. six]).Select(each => each.ToImmutableArray());
    }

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

    private static PackManifest Manifest(string id, params string[] dependsOn)
    {
        var deps = string.Join(", ", dependsOn.Select(each => $"\"{each}\""));
        var text = $$"""
            {
              "id": "{{id}}",
              "version": "1.0.0",
              "gameVersions": "(,)",
              "dependencies": [{{deps}}]
            }
            """;
        var read = PackManifest.Read(id, Encoding.UTF8.GetBytes(text));
        Assert.That(read.Error, Is.Null, $"the test's own manifest for '{id}' did not read");
        return read.Manifest!;
    }
}
