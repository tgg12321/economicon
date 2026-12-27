// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;
using Economicon.Platform;
using Economicon.Quality.Tests;
using Economicon.Render;
using Economicon.UI;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// The game as a player who installed the data mod sees it: the packs the mod ships are handed to the run
/// as folders like any other, and with no code in them they restyle one of the game's screens and add a
/// language the game never shipped (work/m7-idle-mods/goal.md, <i>Data mod</i>). Each claim is checked
/// against a run without the mod, so a restyle that reached nothing, or a colour the game's own look already
/// drew, cannot pass as the mod's work.
/// </summary>
/// <remarks>
/// Each test opens a GPU device and reads its pixels back, so the fixture runs on its own.
/// </remarks>
[TestFixture]
[NonParallelizable]
public class IdleGameModScreensTests
{
    /// <summary>A window the pack's own 420 by 620 panel fits in, so the frames draw the whole screen.</summary>
    private const int Width = 480;
    private const int Height = 700;

    /// <summary>The market screen, which is the screen the mod restyles and words in its own language.</summary>
    private const string TheRestyledScreen = "idle.screens:market";

    /// <summary>The code of the language the mod adds, as its own pack declares it.</summary>
    private const string TheModsLanguage = "de";

    private readonly SavesOfItsOwn _saves = new();

    [OneTimeTearDown]
    public void RemoveWhatTheRunsWrote() => _saves.Dispose();

    /// <summary>
    /// The face the mod's own style puts on the market screen's buttons, as its look file writes it
    /// (<c>#6b4a1e</c>). Nothing in the game's own packs is drawn in it.
    /// </summary>
    private static Rgba TheModsButtonFace => new(0x6b, 0x4a, 0x1e, 255);

    /// <summary>The face the game's own theme puts on them (<c>#263150</c>), which the mod takes off them.</summary>
    private static Rgba TheGamesButtonFace => new(0x26, 0x31, 0x50, 255);

    /// <summary>The fill the mod's own style puts behind the market screen's table rows (<c>#3b2a14</c>).</summary>
    private static Rgba TheModsRowFill => new(0x3b, 0x2a, 0x14, 255);

    /// <summary>
    /// The mod's two packs as they are committed, which is the folder a modder is handed and the folders a
    /// player's own line would name. Nothing copies them anywhere: a run is given a path and opens it.
    /// </summary>
    private static ImmutableArray<string> TheMod =>
    [
        Path.Combine(Worktree.Root, "samples", "IdleGameMod", "pack"),
        Path.Combine(Worktree.Root, "samples", "IdleGameMod", "screens"),
    ];

    /// <summary>
    /// The restyle itself: with the mod's packs loaded the market screen's buttons and table rows are drawn
    /// in the mod's own colours and the colours the game's own theme gave them are off the screen, and with
    /// the game alone it is the other way about. The bug this catches is a style class a mod declares that
    /// never reaches the picture, which no content check would see.
    /// </summary>
    [Test]
    public void Frame_OfTheMarketScreenWithTheDataMod_DrawsItInTheModsOwnColoursAndNotTheGamesOwn()
    {
        var withTheMod = Drawn(TheMod);
        var withoutIt = Drawn([]);

        Assert.Multiple(() =>
        {
            Assert.That(withTheMod.Packs, Does.Contain("idle.mod.screens"), "the mod's screens pack loaded");
            Assert.That(
                PixelsOf(withTheMod.Picture, TheModsButtonFace),
                Is.GreaterThan(0),
                "the face the mod's own style puts on the buttons");
            Assert.That(
                PixelsOf(withTheMod.Picture, TheModsRowFill),
                Is.GreaterThan(0),
                "and the fill it puts behind the table's rows");
            Assert.That(
                PixelsOf(withTheMod.Picture, TheGamesButtonFace),
                Is.Zero,
                "the face the game's own theme gave them is off the screen");
            Assert.That(
                PixelsOf(withoutIt.Picture, TheGamesButtonFace),
                Is.GreaterThan(0),
                "the game alone draws its own face on the same screen");
            Assert.That(
                PixelsOf(withoutIt.Picture, TheModsButtonFace),
                Is.Zero,
                "and nothing of the game is drawn in the mod's");
        });
    }

    /// <summary>
    /// Every other screen keeps the game's own look: the mod gave its style class to the market screen's
    /// widgets alone, so the screen beside it is drawn exactly as the game draws it. The bug this catches is
    /// a mod meant to restyle one screen reaching every screen that holds the same kind of widget.
    /// </summary>
    [Test]
    public void Frame_OfAnotherScreenWithTheDataMod_IsDrawnInTheGamesOwnFill()
    {
        var upgrades = Drawn(TheMod, "idle.screens:upgrades");

        Assert.Multiple(() =>
        {
            Assert.That(
                PixelsOf(upgrades.Picture, TheGamesButtonFace), Is.GreaterThan(0), "the game's own face");
            Assert.That(PixelsOf(upgrades.Picture, TheModsButtonFace), Is.Zero, "and none of the mod's");
            Assert.That(PixelsOf(upgrades.Picture, TheModsRowFill), Is.Zero, "nor its fill behind the rows");
        });
    }

    /// <summary>
    /// The good, the kind of workshop and the upgrade the mod adds are named on the game's own screens, in
    /// the labels the mod's own file gives them: the name of a row comes from the content the load read, so
    /// the game's code knows none of these three. The bug this catches is a name a screen could only show
    /// for content the game itself shipped (work/idle-game-polish/goal.md, <i>Done when</i>).
    /// </summary>
    [TestCase("idle.screens:market", "idle.screens:goods", "gem")]
    [TestCase("idle.screens:workshops", "idle.screens:kinds", "cutter")]
    [TestCase("idle.screens:upgrades", "idle.screens:upgrades-table", "sharper saws")]
    public void Frame_WithTheDataMod_NamesTheRowTheModAddedAsItsOwnFileLabelsIt(
        string screen, string table, string added)
    {
        var shown = Drawn(TheMod, screen).Screen;

        Assert.That(NamesOf(shown.GetProperty("tree"), table), Does.Contain(added));
    }

    /// <summary>
    /// The language the mod adds, chosen as a player chooses it and in use at the next start: the lines the
    /// mod worded are read in its language and the one it left out falls back to the game's own, on the same
    /// screen. The bug this catches is a line with no wording in the language in use coming out blank.
    /// </summary>
    [Test]
    public void SecondStart_InTheLanguageTheModAdds_WordsTheLinesItHasAndFallsBackForTheRest()
    {
        ChooseTheModsLanguage();

        var shown = Drawn(TheMod).Screen;

        var tree = shown.GetProperty("tree");
        Assert.Multiple(() =>
        {
            Assert.That(shown.GetProperty("language").GetString(), Is.EqualTo(TheModsLanguage));
            Assert.That(TextOf(tree, "idle.screens:market-heading"), Is.EqualTo("Markt"));
            Assert.That(TextOf(tree, "idle.screens:sell"), Is.EqualTo("Eine Einheit verkaufen"));
            Assert.That(
                TextOf(tree, "idle.screens:market-purse"),
                Does.StartWith("Münzen: "),
                "the mod's wording with the game's own number put in its place");
            Assert.That(
                TextOf(tree, "idle.screens:market-price"),
                Does.StartWith("Eine Einheit bringt "),
                "the same for the price the simulation published");
            Assert.That(
                TextOf(tree, "idle.screens:switch-auto-sell"),
                Is.EqualTo("Switch selling on its own"),
                "the line the mod left unworded falls back to the game's own language");
        });
    }

    // The run that chooses the mod's language, as a player would: the setting only acts at the next start,
    // so the choice is made, a frame is drawn to hand it to the file, and the run above opens on it.
    private void ChooseTheModsLanguage()
    {
        using var game = IdleGameRun.Open(ALine(TheMod, TheRestyledScreen), IdleGameRun.BesideTheProgram);
        Assert.That(
            game.Choices.Settings.SetChoice(TextLibrary.LanguageSettingId, TheModsLanguage),
            Is.EqualTo(SettingEffect.AtTheNextStart));
        game.Frame();
    }

    // Opens the game over those mod folders, draws until a frame has drawn the whole game, and gives back
    // what that frame put on the screen: the packs it loaded, the screen as a widget tree, and the pixels
    // the frame left in the window.
    private (IReadOnlyList<string> Packs, JsonElement Screen, byte[] Picture) Drawn(
        ImmutableArray<string> mods, string screen = TheRestyledScreen)
    {
        using var game = IdleGameRun.Open(ALine(mods, screen), IdleGameRun.BesideTheProgram);
        WarmedFrame.Warm(game);
        var report = game.Report();
        var picture = new byte[Width * Height * 4];
        game.Host.ReadPixels(picture);
        using var json = JsonDocument.Parse(report.ToJson());
        return (report.Packs, json.RootElement.GetProperty("screen").Clone(), picture);
    }

    // A line that shows one screen of a new game, with the slots and the player folder of this test and the
    // game's own save timer off, so nothing is written behind the test's back.
    private IdleGameArguments ALine(ImmutableArray<string> mods, string screen) =>
        new(IdleGameArguments.FewestTicks,
            IdleGameArguments.DefaultSeed,
            Width,
            Height,
            Report: null,
            _saves.Folder,
            AutosaveSeconds: 0,
            Screen: screen,
            PlayerFolder: _saves.Player,
            Mods: mods);

    private static int PixelsOf(ReadOnlySpan<byte> pixels, Rgba colour)
    {
        var held = 0;
        for (var at = 0; at + 3 < pixels.Length; at += 4)
        {
            if (pixels[at] == colour.Red
                && pixels[at + 1] == colour.Green
                && pixels[at + 2] == colour.Blue
                && pixels[at + 3] == colour.Alpha)
            {
                held++;
            }
        }

        return held;
    }

    // The first cell of every row of a table, which is the column that names what the row is.
    private static IReadOnlyList<string> NamesOf(JsonElement tree, string id)
    {
        foreach (var widget in tree.GetProperty("widgets").EnumerateArray())
        {
            if (string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            {
                return [.. widget.GetProperty("rows").GetProperty("rows").EnumerateArray()
                    .Select(row => row.GetProperty("cells")[0].GetString()!)];
            }
        }

        Assert.Fail($"the screen holds no table called '{id}'");
        return [];
    }

    private static string TextOf(JsonElement tree, string id)
    {
        foreach (var widget in tree.GetProperty("widgets").EnumerateArray())
        {
            if (string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            {
                return widget.GetProperty("text").GetString()!;
            }
        }

        Assert.Fail($"the screen holds no widget called '{id}'");
        return string.Empty;
    }
}
