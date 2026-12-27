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
    private static readonly string[] TheRecipesFile = ["defs/recipes.json"];

    // What an atomic save writes beside the goods file before renaming it over it (WatchFolder.SaveAtomically).
    private const string TheTemporaryFile = "defs/goods.json.tmp";

    // The file whose edit says the watcher is live.
    private const string TheFirstWrite = "watching.txt";

    // Far longer than the file system takes to raise an event for a save, and only ever reached by a watcher
    // that is not watching: a passing test waits out the quiet window and little else.
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(30);

    // Several quiet windows, so a burst that was going to settle has settled by the time nothing is asserted.
    private static readonly TimeSpan LongerThanTheQuietWindow = PackWatch.QuietWindow * 4;

    // One tick past the window, for the watch whose clock a test drives itself.
    private static readonly TimeSpan PastTheWindow = PackWatch.QuietWindow + TimeSpan.FromMilliseconds(1);
    /// <summary>
    /// How long this test waits to see whether an edit goes out while a writer still holds the file. Where
    /// the share mode tells a writer apart none ever does, so a few quiet windows are enough and a PC too
    /// busy to settle the burst cannot make the test fail. Where it cannot
    /// (<see cref="PackSweep.TheShareModeTellsAWriterApart"/>) one always does, and the wait has to be long
    /// enough for a busy PC to report it.
    /// </summary>
    private static readonly TimeSpan WaitForAReportWhileTheWriterHoldsIt =
        PackSweep.TheShareModeTellsAWriterApart ? LongerThanTheQuietWindow : GiveUpAfter;

    /// <summary>
    /// Whether an edit goes out while the writer still holds the file it is writing, which is what the two
    /// systems differ in (work/m5-mod-dev-mode/questions.md, A10).
    /// </summary>
    private static readonly bool TheEditGoesOutWhileTheWriterHoldsIt = !PackSweep.TheShareModeTellsAWriterApart;

    [Test]
    public void TryTakeEdit_AfterAnEditorSavedAFile_ReportsThePackAndTheFile()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        using var watch = PackWatch.Over(Pack, folder.Path, TimeProvider.System);
        WaitUntilTheWatcherIsLive(folder, watch);

        folder.SaveAtomically("defs/goods.json", "{\"price\": 2}");

        var edit = WaitForTheEditOfTheSave(watch);
        Assert.Multiple(() =>
        {
            Assert.That(edit.Pack, Is.EqualTo(Pack));
            Assert.That(WithoutTheTemporaryFile(edit), Is.EqualTo(TheGoodsFile));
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

        var edit = WaitForTheEditOfTheSave(watch);
        Assert.That(WithoutTheTemporaryFile(edit), Is.EqualTo(TheGoodsFile));
    }

    /// <summary>
    /// An editor that writes a file in pieces, holding it open between them, saved once: where the share mode
    /// tells a writer apart no edit goes out while the file is still open, and what a reload reads when one
    /// does is the whole file rather than the first piece. Where it cannot, an edit goes out for the first
    /// piece as well, and the whole file is what the edit after it reads
    /// (work/m5-mod-dev-mode/questions.md, A10).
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
            reportedWhileWriting = SpinWait.SpinUntil(
                () => watch.TryTakeEdit(out _), WaitForAReportWhileTheWriterHoldsIt);
            WriteAndFlush(writing, Whole[6..]);
        }

        var edit = WaitForAnEditPastTheFirstWrite(watch);
        Assert.Multiple(() =>
        {
            Assert.That(
                reportedWhileWriting,
                Is.EqualTo(TheEditGoesOutWhileTheWriterHoldsIt),
                "what went out while the file was still open is not what this system can tell about a writer");
            Assert.That(edit.Files, Is.EqualTo(TheGoodsFile));
            Assert.That(File.ReadAllText(folder.PathOf("defs/goods.json")), Is.EqualTo(Whole));
        });
    }

    /// <summary>
    /// Two saves further apart than the quiet window with nothing asking the watch for an edit between them:
    /// the second save's event settles the first save's burst on the watcher's own thread, where no sweep
    /// runs. What that edit named is the baseline all the same, so the edit after it names the second save's
    /// file and not the first's.
    /// </summary>
    /// <remarks>
    /// The watch under test drives its own clock, as the coalescing tests do, because its burst has to outlive
    /// its window with nobody asking; the folder is real, because a real event is what settles a burst there.
    /// The observer is how the test waits on the first save having been reported at all: asking the watch
    /// itself would settle its burst on the host's thread, which is the other path.
    /// </remarks>
    [Test]
    public void TryTakeEdit_ForTwoSavesWithNothingAskingTheWatch_NamesEachSavesFileInItsOwnEdit()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        folder.Write("defs/recipes.json", "[]");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);
        using var observer = PackWatch.Over(Pack, folder.Path, TimeProvider.System);
        WaitUntilBothAreLive(folder, watch, clock, observer);

        folder.Write("defs/goods.json", "{\"price\": 2}");
        WaitForAnEditPastTheFirstWrite(observer);
        clock.Advance(PastTheWindow);
        folder.Write("defs/recipes.json", "[1, 2]");
        watch.SawChange(folder.PathOf("defs/recipes.json"));
        clock.Advance(PastTheWindow);

        Assert.Multiple(() =>
        {
            Assert.That(watch.TryTakeEdit(out var first), Is.True);
            Assert.That(first.Files, Is.EqualTo(TheGoodsFile), "the two saves came out as one edit");
            Assert.That(watch.TryTakeEdit(out var second), Is.True);
            Assert.That(second.Files, Is.EqualTo(TheRecipesFile), "the first save's file is named twice");
        });
    }

    /// <summary>
    /// The same for a burst that named no file at all: the whole pack went out, and the host reads the whole
    /// pack when it takes that edit, so the edit after it names only what was saved since.
    /// </summary>
    [Test]
    public void TryTakeEdit_ForASaveAfterTheWholePackWentOutUnasked_NamesOnlyWhatWasSavedSince()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        folder.Write("defs/recipes.json", "[]");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);
        using var observer = PackWatch.Over(Pack, folder.Path, TimeProvider.System);
        WaitUntilBothAreLive(folder, watch, clock, observer);

        watch.LostTrack();
        folder.Write("defs/goods.json", "{\"price\": 2}");
        WaitForAnEditPastTheFirstWrite(observer);
        clock.Advance(PastTheWindow);
        folder.Write("defs/recipes.json", "[1, 2]");
        watch.SawChange(folder.PathOf("defs/recipes.json"));
        clock.Advance(PastTheWindow);

        Assert.Multiple(() =>
        {
            Assert.That(watch.TryTakeEdit(out var blanket), Is.True);
            Assert.That(blanket.Files, Is.Empty, "losing track reports the whole pack");
            Assert.That(watch.TryTakeEdit(out var next), Is.True);
            Assert.That(next.Files, Is.EqualTo(TheRecipesFile), "the whole pack went out and is named again");
        });
    }

    /// <summary>
    /// Writes one file and waits for both watches to report it, so what follows cannot race the file system
    /// starting to watch, and takes whatever else that write settled in either of them.
    /// </summary>
    private static void WaitUntilBothAreLive(
        WatchFolder folder, PackWatch watch, FakeTime clock, PackWatch observer)
    {
        folder.Write(TheFirstWrite, string.Empty);
        WaitForAnEdit(observer);
        if (!SpinWait.SpinUntil(() => TookAnEditWithTheClockMovedOn(watch, clock), GiveUpAfter))
        {
            throw new TimeoutException("The watch reported no edit for the write that proves a watcher live.");
        }

        clock.Advance(PastTheWindow);
        TakeEveryEditSettled(watch);
        TakeEveryEditSettled(observer);
    }

    private static bool TookAnEditWithTheClockMovedOn(PackWatch watch, FakeTime clock)
    {
        clock.Advance(PastTheWindow);
        return watch.TryTakeEdit(out _);
    }

    private static void TakeEveryEditSettled(PackWatch watch)
    {
        while (watch.TryTakeEdit(out _))
        {
        }
    }

    private static void WriteAndFlush(FileStream writing, string piece)
    {
        writing.Write(Encoding.UTF8.GetBytes(piece));
        writing.Flush(flushToDisk: true);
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

    // A machine that stalls between the two halves of an atomic save for longer than the quiet window sees two
    // edits: the temporary file's, then the rename's naming both paths. One rename in one burst drops the
    // temporary file, which PackWatchTests hold on a clock of their own.
    private static PackEdit WaitForTheEditOfTheSave(PackWatch watch)
    {
        while (true)
        {
            var edit = WaitForAnEditPastTheFirstWrite(watch);
            if (edit.Files is not [TheTemporaryFile])
            {
                return edit;
            }
        }
    }

    private static IEnumerable<string> WithoutTheTemporaryFile(PackEdit edit) =>
        edit.Files.Where(file => !string.Equals(file, TheTemporaryFile, StringComparison.Ordinal));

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
