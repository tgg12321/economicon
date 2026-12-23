// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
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
    private static readonly NamespacedId Plate = new("idle:plate");
    private static readonly NamespacedId Tool = new("idle:tool");
    private static readonly NamespacedId DigSite = new("idle:digsite");

    [Test]
    public void Workshop_WhoseRecipeTakesNothing_AddsItsOutputEveryRecipeLength()
    {
        using var game = new IdleWorld(IdleWorld.Content());

        game.Advance(5);

        Assert.That(game.Stock(Ore), Is.EqualTo(1));
    }

    [Test]
    public void Workshop_WhoseRecipeTakesOneTick_AddsItsOutputEveryTick()
    {
        using var game = new IdleWorld(IdleWorld.Content(IdleWorld.Pack("quick")));

        // The founding tick and two worked ones. The three ore a pressworks takes are not in stock until the
        // third worked tick, so none of this ore has been pressed yet.
        game.Advance(3);

        Assert.That(game.Stock(Ore), Is.EqualTo(2));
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

        // Two digs finish in the eight ticks after the founding one, and the pressworks is still a third ore
        // short of pressing, so the stock holds both.
        game.Advance(9);

        Assert.That(game.Stock(Ore), Is.EqualTo(2));
    }

    [Test]
    public void Workshop_ShortOfAnInput_TakesNothingAndMakesNothing()
    {
        using var game = new IdleWorld(IdleWorld.Content());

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
        using var game = new IdleWorld(IdleWorld.Content());

        // The third ore arrives on tick 13, and the pressing it pays for takes eight ticks more.
        game.Advance(25);

        Assert.That(game.Stock(Plate), Is.EqualTo(1));
    }

    [Test]
    public void Chain_OfThreeWorkshopKinds_TurnsRawMaterialIntoTheFinishedItem()
    {
        using var game = new IdleWorld(IdleWorld.Content());

        // The second plate is pressed on tick 31, and the tool it pays for takes eleven ticks more.
        game.Advance(43);

        Assert.Multiple(() =>
        {
            Assert.That(game.Stock(Tool), Is.EqualTo(1), "the chain did not reach its finished item");
            Assert.That(game.Stock(Plate), Is.Zero, "the toolworks left the plates it should have taken");
        });
    }

    [TestCase("doubled-input", "idle:press")]
    [TestCase("doubled-late-input", "idle:assemble")]
    public void Workshops_OfAPackWhoseRecipeNamesAGoodTwice_RefuseToBuildTheWorld(string pack, string recipe)
    {
        var defs = IdleWorld.Content(IdleWorld.Pack(pack));

        Assert.That(
            () => new IdleWorld(defs),
            Throws.TypeOf<WorldLoadException>()
                .With.Message.Contains(recipe).And.Message.Contains("idle:ore"));
    }

    [Test]
    public void World_SayingItOwnsMoreWorkshopsThanStand_FailsItsInvariant()
    {
        using var game = new IdleWorld(IdleWorld.Content(), guardsItsStores: false);
        game.Advance(1);

        game.SetWorkshops(DigSite, 99);

        Assert.That(() => game.Advance(1), Throws.TypeOf<InvariantFailedException>());
    }
}
