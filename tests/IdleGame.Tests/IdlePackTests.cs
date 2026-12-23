// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// The numbers the game's own pack is written with. The headroom the game has inside a whole number - the
/// most a greedy player could ever earn - is worked out from these, so a change to any of them is a change
/// to that promise (work/m7-idle-rules/progress.md, T1).
/// </summary>
[TestFixture]
internal sealed class IdlePackTests
{
    private static readonly NamespacedId Digsite = new("idle:digsite");

    [Test]
    public void Pack_OfTheGame_HoldsTheThreeLinksOfItsChain()
    {
        var defs = IdleWorld.Content().Defs;

        Assert.Multiple(() =>
        {
            Assert.That(defs.AllOf<GoodDef>(), Has.Length.EqualTo(3));
            Assert.That(defs.AllOf<RecipeDef>(), Has.Length.EqualTo(3));
            Assert.That(defs.AllOf<WorkshopKindDef>(), Has.Length.EqualTo(3));
        });
    }

    [Test]
    public void WorkshopKind_OfTheGame_CostsWhatTheHeadroomWasWorkedOutFrom()
    {
        var kind = IdleWorld.Content().Defs.Get<WorkshopKindDef>(SlotOf(Digsite));

        Assert.Multiple(() =>
        {
            Assert.That(kind.CostBase, Is.EqualTo(15));
            Assert.That(kind.CostGrowth, Is.EqualTo((Fixed64)115 / (Fixed64)100));
            Assert.That(kind.MostOwned, Is.EqualTo(120));
        });
    }

    private static int SlotOf(NamespacedId id) =>
        IdleWorld.Content().Defs.TryGetSlot(id, out var slot)
            ? slot
            : throw new InvalidOperationException($"The game's pack holds no def called '{id}'.");
}
