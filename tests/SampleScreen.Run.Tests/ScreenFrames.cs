// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using NUnit.Framework;
using SampleScreen.Presentation;

namespace SampleScreen.Run.Tests;

/// <summary>
/// What a frame of the sample's screen does with the simulation's publications, as a test drives it: the two
/// hand-overs the screen reads, taken and given back the way the run's own frame takes them. One place, so
/// every fixture over this screen reads the same path and a publication added later is wired once.
/// </summary>
internal static class ScreenFrames
{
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
