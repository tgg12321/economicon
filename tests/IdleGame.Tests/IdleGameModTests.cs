// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// The pack committed beside the game that changes it the way a modder would, loaded after it: one good,
/// recipe, workshop kind and upgrade added, one of each replaced whole, one of each patched in a field, one
/// of each removed, with a price band and a cost curve among them. The game is written without knowing that
/// anything changes it, so what loading the two together proves is that every number the game plays by is
/// content a mod can reach (work/m7-idle-rules/goal.md, "Moddability").
/// </summary>
[TestFixture]
internal sealed class IdleGameModTests
{
    private static readonly NamespacedId Ore = new("idle:ore");
    private static readonly NamespacedId Plate = new("idle:plate");
    private static readonly NamespacedId Dig = new("idle:dig");
    private static readonly NamespacedId Press = new("idle:press");
    private static readonly NamespacedId Digsite = new("idle:digsite");
    private static readonly NamespacedId Pressworks = new("idle:pressworks");
    private static readonly NamespacedId BiggerBatches = new("idle:bigger-batches");
    private static readonly NamespacedId BetterPrices = new("idle:better-prices");

    /// <summary>What the mod adds: a good of its own, the recipe that makes it, its workshop and an upgrade.</summary>
    private static readonly NamespacedId[] TheDefsTheModAdds =
    [
        new("idle.mod:gem"), new("idle.mod:cut"), new("idle.mod:cutter"), new("idle.mod:sharper-saws"),
    ];

    /// <summary>What the mod takes away: the last link of the game's chain, and the upgrade that hurried it.</summary>
    private static readonly NamespacedId[] TheDefsTheModRemoves =
    [
        new("idle:tool"), new("idle:assemble"), new("idle:toolworks"), new("idle:better-tools"),
    ];

    private static readonly NamespacedId Gem = TheDefsTheModAdds[0];

    private static readonly NamespacedId Cutter = TheDefsTheModAdds[2];

    /// <summary>The pack as it is published beside the binaries, which is how a game is handed one.</summary>
    private static string TheMod =>
        Path.Combine(AppContext.BaseDirectory, "samples", "IdleGameMod", "pack");

    [Test]
    public void Load_OfTheGameAndTheModTogether_HoldsEveryDefTheModAdds()
    {
        var defs = IdleWorld.Content(TheMod).Defs;

        Assert.That(TheDefsTheModAdds.Where(id => !defs.TryGetSlot(id, out _)), Is.Empty);
    }

    [Test]
    public void Load_OfTheGameAndTheModTogether_HoldsNoDefTheModRemoves()
    {
        var defs = IdleWorld.Content(TheMod).Defs;

        Assert.That(TheDefsTheModRemoves.Where(id => defs.TryGetSlot(id, out _)), Is.Empty);
    }

    [Test]
    public void Load_OfTheGameAndTheModTogether_TakesAReplacedDefWholeFromTheMod()
    {
        var defs = IdleWorld.Content(TheMod).Defs;

        Assert.Multiple(() =>
        {
            // The price band of a good, which a replace writes anew: the floor, resting point and ceiling
            // the mod's file says, not the game's.
            var ore = Def<GoodDef>(defs, Ore);
            Assert.That(
                (ore.FloorPrice, ore.RestingPrice, ore.CeilingPrice),
                Is.EqualTo(((Fixed64)2, (Fixed64)5, (Fixed64)10)));
            Assert.That(Def<RecipeDef>(defs, Dig).Ticks, Is.EqualTo(2));
            Assert.That(Def<WorkshopKindDef>(defs, Digsite).CostBase, Is.EqualTo(50));
            Assert.That(Def<UpgradeDef>(defs, BiggerBatches).Cost, Is.EqualTo(300));
        });
    }

    [Test]
    public void Load_OfTheGameAndTheModTogether_PatchesOnlyTheFieldsThePatchNames()
    {
        var defs = IdleWorld.Content(TheMod).Defs;

        Assert.Multiple(() =>
        {
            // A patched price limit: the ceiling the mod names, over the floor and resting point of the
            // game's own file, which the patch says nothing about.
            var plate = Def<GoodDef>(defs, Plate);
            Assert.That(
                (plate.FloorPrice, plate.RestingPrice, plate.CeilingPrice),
                Is.EqualTo(((Fixed64)6, (Fixed64)12, (Fixed64)30)));

            var press = Def<RecipeDef>(defs, Press);
            Assert.That(press.Ticks, Is.EqualTo(4));
            Assert.That(press.Inputs, Has.Count.EqualTo(1));
            Assert.That(press.Inputs![0].Count, Is.EqualTo(3));

            Assert.That(Def<UpgradeDef>(defs, BetterPrices).Cost, Is.EqualTo(900));
        });
    }

    [Test]
    public void Buy_OfTheKindWhoseCostCurveTheModPatched_ChargesWhatThePatchSays()
    {
        // 60 coins a workshop, doubling with each one standing, over the game's 150 coins growing by a
        // seventh: the one standing when the game opens puts the next at 120 and the one after it at 240.
        using var game = new IdleWorld(IdleWorld.Content(TheMod), guardsItsStores: false);
        game.SetCoins(1000);

        game.Buy(Pressworks);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Coins, Is.EqualTo(1000 - 120));
            Assert.That(game.Workshops(Pressworks), Is.EqualTo(2));
            Assert.That(game.NextCost(Pressworks), Is.EqualTo(240));
        });
    }

    [Test]
    public void Advance_WithTheWorkshopTheModAdds_MakesTheGoodItAdds_AndSellingItEarns()
    {
        using var game = new IdleWorld(IdleWorld.Content(TheMod));
        game.Advance(30);
        var made = game.Stock(Gem);

        game.Sell(Gem, 1);
        game.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(game.Workshops(Cutter), Is.EqualTo(1));
            Assert.That(made, Is.Positive);
            Assert.That(game.Sold(Gem), Is.EqualTo(1));
            Assert.That(game.Earned(Gem), Is.Positive);
        });
    }

    [Test]
    public void Fingerprint_OfTheGameAndTheModTogether_DiffersFromTheGameAlone()
    {
        var alone = FingerprintOf();

        var withTheMod = FingerprintOf(TheMod);

        Assert.Multiple(() =>
        {
            Assert.That(withTheMod.Value, Is.Not.EqualTo(alone.Value));
            Assert.That(withTheMod.ContentHash, Is.Not.EqualTo(alone.ContentHash));
            Assert.That(withTheMod.ReasonItDiffersFrom(alone), Does.Contain("idle.mod"));
        });
    }

    /// <summary>The fingerprint a host would take of the game's pack with whatever packs load after it.</summary>
    private static ContentFingerprint FingerprintOf(params string[] folders)
    {
        IModule[] modules = [new IdleModule()];
        using var packs = PackSet.Open([IdlePack.Folder, .. folders]);
        var defTypes = ModuleDefTypes.Of(modules);
        var load = ContentLoad.Of(packs, defTypes, ModuleRuleValues.Of(modules));
        return ContentFingerprint.Of(
            load, packs, defTypes, [new FingerprintedModule(modules[0].Id, modules[0].Version)], code: []);
    }

    private static TDef Def<TDef>(DefDatabase defs, NamespacedId id)
        where TDef : class =>
        defs.TryGetSlot(id, out var slot)
            ? defs.Get<TDef>(slot)
            : throw new InvalidOperationException($"The loaded content holds no def called '{id}'.");
}
