// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// The one fault the game can be asked to plant in itself: a command that puts a good's price a coin under
/// the floor its def gives it, which breaks the rule that holds every price inside its band. It is there to
/// be broken on purpose, so that a failure bundle has a failure to carry, and nothing of the game's own
/// content or play sends it.
/// </summary>
[TestFixture]
internal sealed class PlantedFaultTests
{
    private static readonly NamespacedId Plate = new("idle:plate");

    /// <summary>
    /// The plant breaks the price band rule on the tick that applies it, and names the good it was planted
    /// on: every price is clamped to its band, so a price outside one is the fault the rule is there for.
    /// </summary>
    [Test]
    public void Plant_OfAGood_BreaksThePriceBandRuleOnTheTickThatAppliesIt()
    {
        using var game = new IdleWorld(IdleWorld.Content());
        game.Advance(4);

        game.Plant(Plate);

        var broken = Assert.Throws<InvariantFailedException>(() => game.Advance(1));
        Assert.Multiple(() =>
        {
            Assert.That(broken.Failures[0].Invariant, Is.EqualTo(IdleModule.PricesInBand));
            Assert.That(broken.Failures[0].Module, Is.EqualTo(new NamespacedId("idle:game")));
            Assert.That(broken.Failures[0].Tick, Is.EqualTo(4));
            Assert.That(broken.Failures[0].Message, Does.Contain("idle:plate"));
        });
    }

    /// <summary>
    /// The price the plant leaves is a coin under the good's floor: the smallest fault the rule catches, so
    /// what a reader of the failure sees is the band broken and not a number nothing could have reached.
    /// </summary>
    [Test]
    public void Plant_OfAGood_LeavesItsPriceACoinUnderItsFloor()
    {
        using var game = new IdleWorld(IdleWorld.Content());
        game.Advance(4);

        game.Plant(Plate);

        Assert.Throws<InvariantFailedException>(() => game.Advance(1));
        Assert.That(game.Price(Plate), Is.EqualTo(game.Good(Plate).FloorPrice - Fixed64.One));
    }

    /// <summary>A plant on a good the loaded content does not hold is refused, like a sale of one.</summary>
    [Test]
    public void Plant_OfAGoodTheContentDoesNotHold_IsRefused()
    {
        using var game = new IdleWorld(IdleWorld.Content());

        game.PlantRow(game.Defs.AllOf<GoodDef>().Length);
        game.Advance(1);

        Assert.That(game.Refusal(), Is.EqualTo(IdleModule.NoSuchGood));
    }

    /// <summary>
    /// The game as it ships plants nothing: a run of the shipped pack that sends no plant arms no fault and
    /// breaks no rule, however long the bot plays it.
    /// </summary>
    [Test]
    public void Game_PlayedOnTheShippedPackWithNoPlant_ArmsNoFaultAndBreaksNoRule()
    {
        using var game = new IdleWorld(IdleWorld.Content());
        var bot = new GreedyBot(game.World, game.Defs);

        game.Advance(300, bot.Play);

        Assert.That(game.ArmedPlant(), Is.EqualTo(IdleModule.NothingPlanted));
    }
}
