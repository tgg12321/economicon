// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Persistence;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// A save of a game a mod helped build, read back into a world of the game alone. The data mod committed
/// beside the game adds one good, recipe, workshop kind and upgrade and removes one of each, so a world
/// without it has stores of exactly the same shape with rows that stand for other content: the save has to
/// be refused naming the pack that is gone, and not restored into a game that quietly plays somebody else's
/// numbers (design section 6, work/m7-idle-mods/goal.md, "Saves are honest").
/// </summary>
[TestFixture]
internal sealed class IdleGameModSaveTests
{
    private const int TicksBeforeTheSave = 48;

    /// <summary>The one pack a world of the game alone is missing, as a refusal names it.</summary>
    private static readonly string[] TheModAlone = ["idle.mod"];

    private static string TheMod =>
        Path.Combine(AppContext.BaseDirectory, "samples", "IdleGameMod", "pack");

    // The bug this catches: state whose rows stand for content nothing in the save names, so a load over
    // content the mod is gone from finds nothing missing and restores stock, prices and workshops onto the
    // wrong goods and kinds.
    [Test]
    public void SaveOfAGameTheModHelpedBuild_ReadIntoAWorldOfTheGameAlone_IsRefusedNamingTheMod()
    {
        var save = ASaveOfAGamePlayedWith(TheMod);
        using var alone = new IdleWorld(IdleWorld.Content());
        using var read = new MemoryStream(save);

        var missing = new SaveLoad(read, alone.World, new SaveReadLimits()).ReadTheSave();

        Assert.That(missing, Is.Not.Null, "the save was read into a world the mod's content is gone from");
        Assert.Multiple(() =>
        {
            Assert.That(missing!.Packs, Is.EqualTo(TheModAlone));
            Assert.That(missing.Reason, Does.Contain("idle.mod"));
        });
    }

    // The bug this catches: a refusal where there should be none - the content identity the stores carry
    // naming defs of the game that are still there, which would stop a player loading their own save.
    [Test]
    public void SaveOfAGameTheModHelpedBuild_ReadIntoAWorldWithTheModStillThere_IsRead()
    {
        var save = ASaveOfAGamePlayedWith(TheMod);
        using var again = new IdleWorld(IdleWorld.Content(TheMod));
        using var read = new MemoryStream(save);

        var load = new SaveLoad(read, again.World, new SaveReadLimits());

        Assert.That(load.ReadTheSave(), Is.Null, "the save names content this load does not have");
    }

    // The bug this catches: rows whose content reference is not the def that row stands for, which would
    // make the refusal above name the wrong pack or miss the right one.
    [Test]
    public void EveryRowOfTheGamesContentStores_NamesTheDefThatRowStandsFor()
    {
        var content = IdleWorld.Content(TheMod);
        using var game = new IdleWorld(content);

        Assert.Multiple(() =>
        {
            AssertTheRowsName<GoodDef>(game, content, IdleModule.Prices, IdleModule.PricedGood);
            AssertTheRowsName<WorkshopKindDef>(game, content, IdleModule.Kinds, IdleModule.OwnedKind);
            AssertTheRowsName<UpgradeDef>(game, content, IdleModule.Owned, IdleModule.TheUpgrade);
            AssertTheRowsName<RestartDef>(game, content, IdleModule.Restarted, IdleModule.TheRestart);
        });
    }

    private static void AssertTheRowsName<TDef>(
        IdleWorld game, GameContent content, NamespacedId store, int column)
        where TDef : class
    {
        var references = ((TableStore)game.World.GetStore(store)).Read<ContentRef>(column);
        var defs = content.Defs.AllOf<TDef>();
        Assert.That(references.Length, Is.EqualTo(defs.Length), $"'{store}' has a row per def of its kind");
        for (var row = 0; row < defs.Length; row++)
        {
            content.Defs.TryGetSlot(defs[row].Id, out var slot);
            Assert.That(
                references[row],
                Is.EqualTo(ContentRef.Of(slot)),
                $"row {row} of '{store}' does not name '{defs[row].Id}'");
        }
    }

    // A game a greedy bot has played, written out as a save: a world with workshops, stock and coins in it,
    // so its stores hold numbers against the content the mod's load numbered.
    private static byte[] ASaveOfAGamePlayedWith(string mod)
    {
        var content = IdleWorld.Content(mod);
        using var game = new IdleWorld(content);
        var bot = new GreedyBot(game.World, content.Defs);
        game.Advance(TicksBeforeTheSave, bot.Play);

        using var written = new MemoryStream();
        SaveWriter.Write(
            written,
            new SaveContents
            {
                Snapshot = WorldSnapshot.Of(game.World),
                Modules = SavedModule.AllOf(game.World),
                Stores = SavedStoreVersion.AllOf(game.World),
            });
        return written.ToArray();
    }
}
