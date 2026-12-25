// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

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

    // Several quiet windows, so a burst that was going to settle has settled by the time nothing is asserted.
    private static readonly TimeSpan LongerThanTheQuietWindow = PackWatch.QuietWindow * 4;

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
    /// An editor that writes a file in pieces, holding it open between them, saved once: no edit goes out
    /// while the file is still open, and what a reload reads when one does is the whole file rather than the
    /// first piece.
    /// </summary>
    [Test]
    public void TryTakeEdit_WhileAnEditorWritesAFileInPieces_ReportsItOnlyOnceTheWholeFileIsOnDisk()
    {
        const string Whole = "{\"price\": 2}";
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        using var watch = PackWatch.Over(Pack, folder.Path, TimeProvider.System);
        WaitUntilTheWatcherIsLive(folder, watch);

        bool reportedWhileWriting;
        using (var writing = new FileStream(
            folder.PathOf("defs/goods.json"), FileMode.Create, FileAccess.Write, FileShare.Read))
        {
            WriteAndFlush(writing, Whole[..6]);
            reportedWhileWriting = SomethingWasReportedWithinAFewQuietWindows(watch);
            WriteAndFlush(writing, Whole[6..]);
        }

        var edit = WaitForAnEditPastTheFirstWrite(watch);
        Assert.Multiple(() =>
        {
            Assert.That(reportedWhileWriting, Is.False, "an edit went out while the file was still open");
            Assert.That(edit.Files, Is.EqualTo(TheGoodsFile));
            Assert.That(File.ReadAllText(folder.PathOf("defs/goods.json")), Is.EqualTo(Whole));
        });
    }

    private static void WriteAndFlush(FileStream writing, string piece)
    {
        writing.Write(Encoding.UTF8.GetBytes(piece));
        writing.Flush(flushToDisk: true);
    }

    /// <summary>
    /// Whether an edit comes in the time a settled burst would take. A watch that reports nothing because the
    /// PC was too busy to settle the burst answers the same as one that held the edit back, so this can only
    /// fail a watch that really did report half a save.
    /// </summary>
    private static bool SomethingWasReportedWithinAFewQuietWindows(PackWatch watch) =>
        SpinWait.SpinUntil(() => watch.TryTakeEdit(out _), LongerThanTheQuietWindow);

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
