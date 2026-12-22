// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// What a workshop does with a tick: it takes its recipe's inputs from the shared stock, works for as many
/// ticks as the recipe asks, and adds its output; short of an input it waits and changes nothing. A game's
/// first tick is the one that founds the workshops it starts with - an entity a tick asks for is there from
/// the next tick - so every count below is over the ticks after that one.
/// </summary>
[TestFixture]
internal sealed class WorkshopTests
{
    private static readonly NamespacedId Ore = new("idle:ore");
    private static readonly NamespacedId Plate = new("idlegame.chain:plate");

    [Test]
    public void Workshop_WhoseRecipeTakesNothing_AddsItsOutputEveryRecipeLength()
    {
        using var game = new IdleWorld(IdleWorld.Content());

        game.Advance(5);

        Assert.That(game.Stock(Ore), Is.EqualTo(1));
    }

    [Test]
    public void Workshop_PartWayThroughItsRecipe_HasAddedNothingYet()
    {
        using var game = new IdleWorld(IdleWorld.Content());

        game.Advance(4);

        Assert.That(game.Stock(Ore), Is.Zero);
    }

    [Test]
    public void Workshop_OverSeveralRuns_AddsItsOutputOnceARun()
    {
        using var game = new IdleWorld(IdleWorld.Content());

        game.Advance(13);

        Assert.That(game.Stock(Ore), Is.EqualTo(3));
    }

    [Test]
    public void Workshop_ShortOfAnInput_TakesNothingAndMakesNothing()
    {
        using var game = new IdleWorld(IdleWorld.Content(IdleWorld.Pack("chain")));

        // Twelve ticks give the digsite two ore, one short of the three a plate takes.
        game.Advance(12);

        Assert.Multiple(() =>
        {
            Assert.That(game.Stock(Ore), Is.EqualTo(2), "the pressworks took ore it could not use");
            Assert.That(game.Stock(Plate), Is.Zero, "the pressworks pressed a plate out of nothing");
        });
    }

    [Test]
    public void Workshop_WithItsInputsInStock_TakesThemAndAddsItsOutput()
    {
        using var game = new IdleWorld(IdleWorld.Content(IdleWorld.Pack("chain")));

        // The third ore arrives on tick 13, and the pressing it pays for takes eight ticks more.
        game.Advance(25);

        Assert.That(game.Stock(Plate), Is.EqualTo(1));
    }
}
