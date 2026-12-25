// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;

using NUnit.Framework;

namespace Economicon.HotReload.Tests;

/// <summary>
/// What a real <see cref="FileSystemWatcher"/> over a real folder reports for a real save, so the wiring the
/// coalescing tests drive by hand is shown to be the wiring a save goes through. These wait on the file
/// system, which the coalescing tests never do, so they are slow and run in the full check.
/// </summary>
[Category("Slow")]
public class PackWatchOverARealFolderTests
{
    private const string Pack = "base";

    private static readonly string[] TheGoodsFile = ["defs/goods.json"];

    // The file whose edit says the watcher is live.
    private const string TheFirstWrite = "watching.txt";

    // Far longer than the file system takes to raise an event for a save, and only ever reached by a watcher
    // that is not watching: a passing test waits out the quiet window and little else.
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(30);

    [Test]
    public void TryTakeEdit_AfterAnEditorSavedAFile_ReportsThePackAndTheFile()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        using var watch = PackWatch.Over(Pack, folder.Path, TimeProvider.System);
        WaitUntilTheWatcherIsLive(folder, watch);

        folder.SaveAtomically("defs/goods.json", "{\"price\": 2}");

        var edit = WaitForAnEditPastTheFirstWrite(watch);
        Assert.Multiple(() =>
        {
            Assert.That(edit.Pack, Is.EqualTo(Pack));
            Assert.That(edit.Files, Is.EqualTo(TheGoodsFile));
        });
    }

    [Test]
    public void TryTakeEdit_AfterTheWatcherLostTrack_StillReportsTheNextSave()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        using var watch = PackWatch.Over(Pack, folder.Path, TimeProvider.System);
        WaitUntilTheWatcherIsLive(folder, watch);
        watch.LostTrack();
        Assert.That(WaitForAnEditPastTheFirstWrite(watch).Files, Is.Empty, "losing track reports the whole pack");

        folder.SaveAtomically("defs/goods.json", "{\"price\": 2}");

        Assert.That(WaitForAnEditPastTheFirstWrite(watch).Files, Is.EqualTo(TheGoodsFile));
    }

    /// <summary>
    /// Writes one file and waits for its edit, so what follows cannot race the file system starting to watch.
    /// </summary>
    private static void WaitUntilTheWatcherIsLive(WatchFolder folder, PackWatch watch)
    {
        folder.Write(TheFirstWrite, string.Empty);
        WaitForAnEdit(watch);
    }

    // One write can raise two events, and on a slow machine the second comes after the quiet window has already
    // reported the first: an edit of that file alone is the write that proved the watcher live, reported again.
    private static PackEdit WaitForAnEditPastTheFirstWrite(PackWatch watch)
    {
        while (true)
        {
            var edit = WaitForAnEdit(watch);
            if (edit.Files is not [TheFirstWrite])
            {
                return edit;
            }
        }
    }

    private static PackEdit WaitForAnEdit(PackWatch watch)
    {
        // Spins, then yields, then waits on the clock, so the core is free for the game the owner is playing.
        // Only these tests wait on real time; the coalescing tests drive the clock themselves.
        PackEdit taken = default;
        if (!SpinWait.SpinUntil(() => watch.TryTakeEdit(out taken), GiveUpAfter))
        {
            throw new TimeoutException("The watcher reported no edit for the save the test made.");
        }

        return taken;
    }
}
