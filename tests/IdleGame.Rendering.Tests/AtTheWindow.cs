// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Platform;
using Economicon.UI;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// One hand at the open window: where on screen a player can click a widget, a whole click of the real mouse
/// at those pixels, and a press of the real key the player's own bindings put an action on. Every one of them
/// is injected as the system's own events are and reaches the game only through the host's input step, so a
/// test written with these proves a person at the window can play and not merely that the screens answer.
/// </summary>
internal static class AtTheWindow
{
    /// <summary>
    /// How many widgets of a screen the keyboard walks past before a test gives up looking for one. A screen
    /// of this game holds a dozen widgets, so anything past this is a focus order that never comes round.
    /// </summary>
    private const int MostTabStopsWalked = 64;

    /// <summary>
    /// Where on screen a player can click a widget: the middle of its own pixels cut down to the pixels of
    /// every container it sits in, because a widget laid out past its container's edge is drawn and answers
    /// the pointer only where that container shows it. Read out of the widget tree the run reports, which is
    /// what an agent sees of the screen (.claude/rules/visibility.md).
    /// </summary>
    public static (int X, int Y) WhereAPlayerCanClick(IdleGameRun game, string id)
    {
        using var json = JsonDocument.Parse(game.Report().ToJson());
        var widgets = json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets");
        var at = TheWidgetCalled(widgets, id);
        var box = PixelBoxOf(widgets[at]);
        for (var parent = widgets[at].GetProperty("parent").GetInt32();
             parent >= 0;
             parent = widgets[parent].GetProperty("parent").GetInt32())
        {
            box = TheOverlapOf(box, PixelBoxOf(widgets[parent]));
        }

        Assert.That(box.Width, Is.GreaterThan(0), $"no pixel of '{id}' is on screen");
        Assert.That(box.Height, Is.GreaterThan(0), $"no pixel of '{id}' is on screen");
        return (box.X + (box.Width / 2), box.Y + (box.Height / 2));
    }

    public static int TheWidgetCalled(JsonElement widgets, string id)
    {
        for (var at = 0; at < widgets.GetArrayLength(); at++)
        {
            if (string.Equals(widgets[at].GetProperty("id").GetString(), id, StringComparison.Ordinal))
            {
                return at;
            }
        }

        Assert.Fail($"the screen holds no widget called '{id}'");
        return -1;
    }

    public static (int X, int Y, int Width, int Height) PixelBoxOf(JsonElement widget)
    {
        var box = widget.GetProperty("pixelBounds");
        return (box.GetProperty("x").GetInt32(), box.GetProperty("y").GetInt32(),
            box.GetProperty("width").GetInt32(), box.GetProperty("height").GetInt32());
    }

    public static (int X, int Y, int Width, int Height) TheOverlapOf(
        (int X, int Y, int Width, int Height) box, (int X, int Y, int Width, int Height) clip)
    {
        var left = Math.Max(box.X, clip.X);
        var top = Math.Max(box.Y, clip.Y);
        return (left,
            top,
            Math.Min(box.X + box.Width, clip.X + clip.Width) - left,
            Math.Min(box.Y + box.Height, clip.Y + clip.Height) - top);
    }

    // A whole click of the real mouse at those pixels, injected as the system sends one, and the one frame
    // that reports it to the screen. What the widget under it is bound to is asked for by the frame after,
    // because opening a screen reads the loaded defs and never happens inside a frame.
    public static void ClickAt(IdleGameRun game, int x, int y)
    {
        game.Host.Injection.MoveMouse(x, y, 0, 0);
        game.Host.Injection.PressMouseButton(MouseButton.Left, x, y);
        game.Host.Injection.ReleaseMouseButton(MouseButton.Left, x, y);
        game.Frame();
    }

    // Clicks the middle of one row of a table of the screen on view, at the pixels the screen itself says
    // that row is drawn in: the table reports where its topmost row stands and how tall a row is, and every
    // row below it is that box moved down by its height. Whether the click really landed on the row asked
    // for is the caller's to say.
    public static void ClickAtTheRow(IdleGameRun game, string id, int row)
    {
        using var json = JsonDocument.Parse(game.Report().ToJson());
        var widgets = json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets");
        var table = widgets[TheWidgetCalled(widgets, id)].GetProperty("state");
        var first = table.GetProperty("firstRowShown").GetInt32();
        var height = table.GetProperty("rowHeightInPixels").GetInt32();
        Assert.That(first, Is.Zero, $"'{id}' does not show its rows from the first");
        ClickAt(
            game,
            table.GetProperty("firstRowXInPixels").GetInt32()
                + (table.GetProperty("rowWidthInPixels").GetInt32() / 2),
            table.GetProperty("firstRowYInPixels").GetInt32() + (height * row) + (height / 2));
    }

    // One press and release of the real key the player's own bindings put that action on, injected as the
    // system sends one, and the one frame that reports it to the screen. The key is read off the loaded
    // bindings, so a pack or a player that moved the action onto another key moves this with it.
    public static void PressTheKeyBoundTo(IdleGameRun game, NavigationAction action) =>
        PressTheKeyBoundTo(game, NavigationActions.IdOf(action));

    /// <summary>
    /// The same for an action of the game's own rather than one of the engine's navigation: the key is read
    /// off the loaded bindings and pressed as the system sends one.
    /// </summary>
    public static void PressTheKeyBoundTo(IdleGameRun game, NamespacedId action)
    {
        Assert.That(game.Host.Bindings.TryKey(action, out var key), Is.True, $"no key is bound to {action}");
        game.Host.Injection.PressKey(key);
        game.Frame();
        game.Host.Injection.ReleaseKey(key);
    }

    // One click of the real mouse on the widget of that ID, with a frame drawn after it so whatever screen
    // it opened is laid out and can be clicked in turn.
    public static string? PressByPointer(IdleGameRun game, string id)
    {
        var (x, y) = AtTheWindow.WhereAPlayerCanClick(game, id);
        AtTheWindow.ClickAt(game, x, y);
        game.Frame();
        return game.Screens.Screen?.ToString();
    }

    // Walks the screen's focus order with the real key bound to moving the focus on, until the widget of that
    // ID holds the keyboard, checking as it goes that each frame's report names the widget the screen says is
    // focused. Answers what is focused.
    public static string? FocusByTheKeyboard(IdleGameRun game, string id)
    {
        for (var stop = 0; stop < MostTabStopsWalked; stop++)
        {
            AtTheWindow.PressTheKeyBoundTo(game, NavigationAction.FocusTheNext);
            Assert.That(
                game.Report().Screen.Focused,
                Is.EqualTo(game.Screens.Focused),
                "the frame's report and the screen disagree about which widget holds the keyboard");
            if (string.Equals(game.Screens.Focused, id, StringComparison.Ordinal))
            {
                return game.Screens.Focused;
            }
        }

        Assert.Fail($"the keyboard did not reach '{id}' in {MostTabStopsWalked} stops of the focus order");
        return null;
    }

    public static string? PressTheFocusedWidget(IdleGameRun game)
    {
        Assert.That(game.Screens.Focused, Is.Not.Null, "nothing holds the keyboard to activate");
        AtTheWindow.PressTheKeyBoundTo(game, NavigationAction.Activate);
        game.Frame();
        return game.Screens.Screen?.ToString();
    }

    // The row picked in a table of the screen on view, read out of the widget tree the run reports rather
    // than out of the widget, because what the test is about is what a player picked on the screen.
    public static int RowPicked(IdleGameRun game, string id)
    {
        using var json = JsonDocument.Parse(game.Report().ToJson());
        var tree = json.RootElement.GetProperty("screen").GetProperty("tree");
        foreach (var widget in tree.GetProperty("widgets").EnumerateArray())
        {
            if (string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            {
                return widget.GetProperty("state").GetProperty("selectedRow").GetInt32();
            }
        }

        Assert.Fail($"the screen holds no widget called '{id}'");
        return -1;
    }
}
