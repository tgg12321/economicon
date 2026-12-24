// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI.Tests;

/// <summary>
/// A screen cleared and built again from nothing every frame, the way a game's interface is: how many widgets
/// it holds is drawn from that frame's own seeded stream, and every widget's height says which frame laid it
/// out. An answer holding two frames' widgets, or a parent counting children a later frame gave it, shows up
/// as a height or a count that does not agree with the frame the answer names.
/// </summary>
internal sealed class RebuiltScreen
{
    /// <summary>The fewest buttons a frame puts on the screen, besides the root that holds them.</summary>
    internal const int FewestButtons = 60;

    /// <summary>The most, which keeps the whole screen inside one answer so nothing is read back paged.</summary>
    internal const int MostButtons = ScreenCopy.DefaultLimit - 1;

    /// <summary>The widget every button hangs from, which is the only widget with children.</summary>
    internal const int Root = WidgetTree.Root;

    private const int PixelSize = 2;
    private const int ScreenWidth = 2560;
    private const int ScreenHeight = 1440;

    // The heights a frame picks from, and the shortest of them. More than a handful, so two frames near each
    // other almost never agree and a mixed answer is caught rather than passed.
    private const int ShortestButton = 4;
    private const int HeightsInTurn = 29;

    private static readonly WorldSeed Seed = new(20_261_224);
    private static readonly NamespacedId TheScreensOwnStream = new("engine:rebuilt-screen");

    private readonly FixedAdvanceFontFace _face = new();
    private readonly WidgetTree _screen = new();

    /// <summary>The screen as the last frame left it.</summary>
    internal WidgetTree Screen => _screen;

    /// <summary>The height every widget a frame lays out is given, which names that frame in its bounds.</summary>
    internal static int ButtonHeightAt(long frame) => ShortestButton + (int)(frame % HeightsInTurn);

    /// <summary>How many buttons the frame numbered <paramref name="frame"/> puts on the screen.</summary>
    internal static int ButtonsAt(long frame)
    {
        var buttons = RandomSource.ForChunk(Seed, TheScreensOwnStream, chunk: 0, frame);
        return (int)buttons.NextLong(FewestButtons, MostButtons + 1);
    }

    /// <summary>
    /// Clears the screen and builds that frame's one from nothing, then lays it out, which is the whole of
    /// what a frame does before it serves an agent.
    /// </summary>
    internal void BuildFor(long frame)
    {
        var height = ButtonHeightAt(frame);
        _screen.Clear();
        var kind = _screen.KindFor(WidgetTree.Button);
        _screen.SetLayout(Root, new WidgetLayout { Height = height });
        var buttons = ButtonsAt(frame);
        for (var button = 0; button < buttons; button++)
        {
            // Named by its place in the tree rather than by a name of its own, so a thousand rebuilds cost the
            // run no strings and the ID a button answers by is still the one an agent would drive it with.
            _screen.Add(Root, kind, new WidgetLayout { Height = height }, new ButtonWidget("buy", _face, PixelSize));
        }

        _screen.LayOut(ScreenWidth, ScreenHeight);
    }
}
