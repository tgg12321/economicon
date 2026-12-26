// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Quality.Tests;
using Economicon.Render;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace IdleGame.Run.Tests;

/// <summary>
/// The text of a picked table row read against the fill behind it, in every look the game ships: the look
/// its own screens are drawn in and the one its data mod puts on the market screen. The goal's recording
/// showed that text all but gone on the green a picked row is filled with
/// (work/idle-game-polish/goal.md, <i>Readable at a glance</i>), which no test of the colours alone would
/// catch: a colour is only wrong beside the one it is drawn on.
/// </summary>
public class PickedRowReadsTests
{
    /// <summary>
    /// The contrast a picked row's text holds against its fill, as a ratio of their relative luminances. 4.5
    /// to 1 is what WCAG 2.2 asks of text at a reading size (success criterion 1.4.3, Contrast (Minimum)),
    /// and the engine's own neutral look already holds 6.3 to 1, so no shipped look has to be dimmer than
    /// the engine's.
    /// </summary>
    private const double LeastContrast = 4.5;

    /// <summary>The look every screen of the game is drawn in.</summary>
    private static NamespacedId Dusk => new("idle.screens:dusk");

    /// <summary>The style class the data mod puts on the market screen's widgets, with a look of its own.</summary>
    private const string TheModsClass = "market";

    /// <summary>
    /// The data mod's two packs as they are committed, so the class it styles is resolved from the files a
    /// player would install and not from a copy.
    /// </summary>
    private static ImmutableArray<string> TheDataMod =>
    [
        Path.Combine(Worktree.Root, "samples", "IdleGameMod", "pack"),
        Path.Combine(Worktree.Root, "samples", "IdleGameMod", "screens"),
    ];

    /// <summary>
    /// Every table style of the look, with and without the mod's class over it: the row a click picks is
    /// filled with the style's accent and its text drawn in the ink the style keeps for a picked row, so the
    /// two are read against each other. Put the ink back as it was and the game's own look falls to 1.4
    /// to 1, which is what the recording showed.
    /// </summary>
    [TestCase(null, TestName = "Resolve_ThePickedRowOfTheGamesOwnLook_IsReadAgainstItsFill")]
    [TestCase(TheModsClass, TestName = "Resolve_ThePickedRowOfTheModsMarketLook_IsReadAgainstItsFill")]
    public void Resolve_ThePickedRowOfAShippedLook_HoldsTheContrastTextIsReadAt(string? styleClass)
    {
        var theme = TheLookTheGameShips();
        var style = theme.StyleOf(WidgetTree.Table, styleClass);
        ref readonly var resolved = ref theme.Style(style);

        var fill = resolved.Accent ?? NeutralLook.SelectedRow;

        // The same fall-back the table itself draws by: the ink kept for a picked row, else the ink of every
        // row, else the engine's own.
        var ink = resolved.SelectedForeground ?? resolved.Foreground ?? NeutralLook.SelectedRowText;
        Assert.That(
            ContrastBetween(ink, fill),
            Is.GreaterThanOrEqualTo(LeastContrast),
            $"the contrast of a picked row's text against its fill, {ink} on {fill}");
    }

    /// <summary>
    /// The resolved look of a run that loaded the game's own packs and its data mod, read through the same
    /// call the frame thread's switch resolves it by.
    /// </summary>
    private static ResolvedTheme TheLookTheGameShips()
    {
        using var packs = IdleGameRun.OpenThePacks(IdleGameRun.BesideTheProgram, TheDataMod);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var content = IdleGameRun.TheContent(packs, log, new InputBindings());
        var faults = new List<ContentError>();
        var switched = content.Look.Content.Switching(Dusk, "en")(faults);

        Assert.That(faults, Is.Empty, "the faults resolving the look reported");
        Assert.That(switched, Is.Not.Null, "the look the switch resolved");
        return switched!.Theme;
    }

    // The contrast of two opaque colours as WCAG 2.2 defines it: the lighter one's relative luminance plus a
    // twentieth over the darker one's plus a twentieth.
    private static double ContrastBetween(Rgba ink, Rgba fill)
    {
        var one = LuminanceOf(ink);
        var other = LuminanceOf(fill);
        return (Math.Max(one, other) + 0.05) / (Math.Min(one, other) + 0.05);
    }

    private static double LuminanceOf(Rgba colour) =>
        (0.2126 * ChannelOf(colour.Red)) + (0.7152 * ChannelOf(colour.Green)) + (0.0722 * ChannelOf(colour.Blue));

    // One channel of sRGB made linear, which is what luminance is weighed over.
    private static double ChannelOf(byte channel)
    {
        var part = channel / 255.0;
        return part <= 0.03928 ? part / 12.92 : Math.Pow((part + 0.055) / 1.055, 2.4);
    }
}
