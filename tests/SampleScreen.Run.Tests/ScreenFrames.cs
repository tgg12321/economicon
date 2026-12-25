// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using Economicon.UI;
using NUnit.Framework;
using SampleScreen.Presentation;

namespace SampleScreen.Run.Tests;

/// <summary>
/// What a frame of the sample's screen does with the simulation's publications, and what a player does to it,
/// as a test drives them: the hand-overs the screen reads, taken and given back the way the run's own frame
/// takes them, and the pointer rested on a widget. One place, so every fixture over this screen drives the
/// same path and a publication added later is wired once.
/// </summary>
internal static class ScreenFrames
{
    /// <summary>
    /// How far the pointer has to rest before a note opens, in milliseconds, past the engine's own delay.
    /// </summary>
    internal const long RestedLongEnough = 10_000;

    /// <summary>
    /// Rests the pointer over the middle of one widget and lays the screen out again, so a note about that
    /// widget is open in the tree the next copy takes. Two pointer frames, the second long enough after the
    /// first that the note's delay has passed: a tooltip's clock is the frames reported to the screen and
    /// nothing else.
    /// </summary>
    internal static void RestThePointerOn(
        ScreenView view, string id, int widthInPixels, int heightInPixels, UiScale scale)
    {
        ArgumentNullException.ThrowIfNull(view);
        var box = view.Tree.PixelRectangleOf(view.Tree.WidgetOf(id));
        var x = box.X + (box.Width / 2);
        var y = box.Y + (box.Height / 2);
        view.Tree.ReportPointer(new PointerFrame(x, y) { AtMilliseconds = 0 });
        view.Tree.ReportPointer(new PointerFrame(x, y) { AtMilliseconds = RestedLongEnough });
        view.Draw(widthInPixels, heightInPixels, scale, TreeJson.ADrawList());
    }

    /// <summary>Runs one tick of <paramref name="world"/> and takes what it published into the screen.</summary>
    internal static void TakeTheNextTickOf(World world, ScreenView view)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Advance();
        TakeTheEntries(view);
        TakeTheRange(view);
        TakeTheLines(view);
    }

    /// <summary>Takes the newest publication of the chart's range, or fails if the tick published none.</summary>
    internal static void TakeTheRange(ScreenView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        Assert.That(view.RangeHandover.TryTake(out var published), Is.True, "the tick published no range");
        try
        {
            view.ShowTheRange(published.Tick, published.Rows);
        }
        finally
        {
            view.RangeHandover.Release();
        }
    }

    /// <summary>Takes the newest publication of the list's lines, or fails if the tick published none.</summary>
    internal static void TakeTheLines(ScreenView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        Assert.That(view.Handover.TryTake(out var published), Is.True, "the tick published no lines");
        try
        {
            view.Show(published.Tick, published.Rows);
        }
        finally
        {
            view.Handover.Release();
        }
    }

    /// <summary>Takes the newest publication of the table's entries, or fails if the tick published none.</summary>
    internal static void TakeTheEntries(ScreenView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        Assert.That(view.EntryHandover.TryTake(out var published), Is.True, "the tick published no entries");
        try
        {
            view.ShowEntries(published.Tick, published.Rows);
        }
        finally
        {
            view.EntryHandover.Release();
        }
    }
}
