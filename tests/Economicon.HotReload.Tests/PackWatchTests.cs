// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;

using NUnit.Framework;

namespace Economicon.HotReload.Tests;

/// <summary>
/// The coalescing tests drive the watcher's events and its clock themselves, so none of them waits on a real
/// save: what a real <see cref="FileSystemWatcher"/> raises for a real save is in
/// <see cref="PackWatchOverARealFolderTests"/>, and the bursts replayed here are the ones it was measured
/// raising (work/m3-hot-reload/progress.md, T1).
/// </summary>
public class PackWatchTests
{
    private const string Pack = "base";

    private static readonly string[] TheGoodsFile = ["defs/goods.json"];
    private static readonly string[] TheRecipesFile = ["defs/recipes.json"];
    private static readonly string[] BothDefFiles = ["defs/goods.json", "defs/recipes.json"];

    private static readonly TimeSpan PastTheWindow = PackWatch.QuietWindow + TimeSpan.FromMilliseconds(1);
    private static readonly TimeSpan WellInsideTheWindow = PackWatch.QuietWindow / 2;
    private static readonly TimeSpan PastTheWait = PackWatch.WaitForAWriterAtMost + TimeSpan.FromMilliseconds(1);

    [Test]
    public void TryTakeEdit_WithNothingChanged_ReportsNothing()
    {
        using var folder = WatchFolder.Create();
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        clock.Advance(PastTheWindow);

        Assert.That(watch.TryTakeEdit(out _), Is.False);
    }

    [Test]
    public void TryTakeEdit_BeforeTheQuietWindowHasPassed_ReportsNothing()
    {
        using var folder = WatchFolder.Create();
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        watch.SawChange(folder.PathOf("defs/goods.json"));
        clock.Advance(WellInsideTheWindow);

        Assert.That(watch.TryTakeEdit(out _), Is.False);
    }

    [Test]
    public void TryTakeEdit_ForEventsInsideTheQuietWindow_ReportsOneEditNamingEveryFile()
    {
        using var folder = WatchFolder.Create();
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        watch.SawChange(folder.PathOf("defs/goods.json"));
        clock.Advance(WellInsideTheWindow);
        watch.SawChange(folder.PathOf("defs/recipes.json"));
        clock.Advance(PastTheWindow);

        Assert.That(watch.TryTakeEdit(out var edit), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(edit.Pack, Is.EqualTo(Pack));
            Assert.That(edit.Files, Is.EqualTo(BothDefFiles));
            Assert.That(watch.TryTakeEdit(out _), Is.False);
        });
    }

    [Test]
    public void TryTakeEdit_ForBurstsFurtherApartThanTheQuietWindow_ReportsOneEditEach()
    {
        using var folder = WatchFolder.Create();
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        watch.SawChange(folder.PathOf("defs/goods.json"));
        clock.Advance(PastTheWindow);
        watch.SawChange(folder.PathOf("defs/recipes.json"));
        clock.Advance(PastTheWindow);

        Assert.Multiple(() =>
        {
            Assert.That(watch.TryTakeEdit(out var first), Is.True);
            Assert.That(first.Files, Is.EqualTo(TheGoodsFile));
            Assert.That(watch.TryTakeEdit(out var second), Is.True);
            Assert.That(second.Files, Is.EqualTo(TheRecipesFile));
            Assert.That(watch.TryTakeEdit(out _), Is.False);
        });
    }

    /// <summary>
    /// A burst that outlived its quiet window settles where the watcher's own thread runs, and no sweep runs
    /// there: what that edit named has to become the baseline all the same, or the next edit names those
    /// files again and the host reloads them for nothing.
    /// </summary>
    [Test]
    public void TryTakeEdit_AfterABurstSettledWhereNoSweepRuns_DoesNotNameItsFilesInTheNextEdit()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        folder.Write("defs/recipes.json", "[]");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        // The second save's event is what settles the first save's burst, on the file system's thread.
        folder.Write("defs/goods.json", "{\"price\": 2}");
        watch.SawChange(folder.PathOf("defs/goods.json"));
        clock.Advance(PastTheWindow);
        folder.Write("defs/recipes.json", "[1, 2]");
        watch.SawChange(folder.PathOf("defs/recipes.json"));
        clock.Advance(PastTheWindow);

        Assert.Multiple(() =>
        {
            Assert.That(watch.TryTakeEdit(out var first), Is.True);
            Assert.That(first.Files, Is.EqualTo(TheGoodsFile));
            Assert.That(watch.TryTakeEdit(out var second), Is.True);
            Assert.That(second.Files, Is.EqualTo(TheRecipesFile), "the first save's file is named twice");
            Assert.That(watch.TryTakeEdit(out _), Is.False);
        });
    }

    /// <summary>
    /// The same for an edit that named no file at all: the whole pack went out, so the whole pack is the
    /// baseline the next edit is measured against.
    /// </summary>
    [Test]
    public void TryTakeEdit_AfterTheWholePackSettledWhereNoSweepRuns_NamesOnlyWhatChangedSince()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        folder.Write("defs/goods.json", "{\"price\": 2}");
        watch.LostTrack();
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
    /// The six events one such save raised on this machine, in the order the file system gave them: the
    /// temporary file appearing and being written, the folder holding it changing twice, the original being
    /// deleted, and the temporary file taking its place.
    /// </summary>
    [Test]
    public void TryTakeEdit_ForATemporaryFileRenamedOverTheOriginal_ReportsOneEditNamingTheFileSaved()
    {
        using var folder = WatchFolder.Create();
        folder.WriteFolder("defs");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        watch.SawChange(folder.PathOf("defs/goods.json.tmp"));
        watch.SawChange(folder.PathOf("defs/goods.json.tmp"));
        watch.SawChange(folder.PathOf("defs"));
        watch.SawChange(folder.PathOf("defs/goods.json"));
        watch.SawRename(folder.PathOf("defs/goods.json"), folder.PathOf("defs/goods.json.tmp"));
        watch.SawChange(folder.PathOf("defs"));
        clock.Advance(PastTheWindow);

        Assert.That(watch.TryTakeEdit(out var edit), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(edit.Pack, Is.EqualTo(Pack));
            Assert.That(edit.Files, Is.EqualTo(TheGoodsFile));
            Assert.That(watch.TryTakeEdit(out _), Is.False);
        });
    }

    /// <summary>
    /// A file moved to another name inside the pack, which no save writes a temporary file for: the path it
    /// left is as much a change as the path it took, and only an edit naming both lets the preparation step
    /// see that the old file is gone.
    /// </summary>
    [Test]
    public void TryTakeEdit_ForAPackFileRenamedToAnotherName_ReportsAnEditNamingBothPaths()
    {
        using var folder = WatchFolder.Create();
        folder.WriteFolder("defs");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        watch.SawRename(folder.PathOf("defs/recipes.json"), folder.PathOf("defs/goods.json"));
        clock.Advance(PastTheWindow);

        Assert.That(watch.TryTakeEdit(out var edit), Is.True);
        Assert.That(edit.Files, Is.EqualTo(BothDefFiles));
    }

    [Test]
    public void TryTakeEdit_ForADeletedFile_ReportsAnEditNamingIt()
    {
        using var folder = WatchFolder.Create();
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        watch.SawChange(folder.PathOf("defs/goods.json"));
        clock.Advance(PastTheWindow);

        Assert.That(watch.TryTakeEdit(out var edit), Is.True);
        Assert.That(edit.Files, Is.EqualTo(TheGoodsFile));
    }

    /// <summary>
    /// The watcher never opens a file, so a file nothing can read is reported like any other and the
    /// preparation step is what judges it.
    /// </summary>
    [Test]
    public void TryTakeEdit_ForAFileNothingElseCanOpen_ReportsAnEditNamingIt()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        using var held = new FileStream(
            folder.PathOf("defs/goods.json"), FileMode.Open, FileAccess.Read, FileShare.None);
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        watch.SawChange(folder.PathOf("defs/goods.json"));
        clock.Advance(PastTheWindow);

        Assert.That(watch.TryTakeEdit(out var edit), Is.True);
        Assert.That(edit.Files, Is.EqualTo(TheGoodsFile));
    }

    /// <summary>
    /// Windows answers an overflowed watcher buffer with a blanket notification and no file names at all
    /// (FileSystemWatcher.InternalBufferSize), so the edit says the pack changed and names no file.
    /// </summary>
    [Test]
    public void TryTakeEdit_AfterTheWatcherLostTrack_ReportsAnEditNamingNoFile()
    {
        using var folder = WatchFolder.Create();
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        watch.SawChange(folder.PathOf("defs/goods.json"));
        watch.LostTrack();
        clock.Advance(PastTheWindow);

        Assert.That(watch.TryTakeEdit(out var edit), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(edit.Pack, Is.EqualTo(Pack));
            Assert.That(edit.Files, Is.Empty);
        });
    }

    /// <summary>A renamed folder changes the path of every file under it, so the whole pack has to be read again.</summary>
    [Test]
    public void TryTakeEdit_ForARenamedFolder_ReportsAnEditNamingNoFile()
    {
        using var folder = WatchFolder.Create();
        folder.WriteFolder("definitions");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        watch.SawRename(folder.PathOf("definitions"), folder.PathOf("defs"));
        clock.Advance(PastTheWindow);

        Assert.That(watch.TryTakeEdit(out var edit), Is.True);
        Assert.That(edit.Files, Is.Empty);
    }

    /// <summary>
    /// An editor that writes a file in several steps raises an event for each one, and the modder saved once:
    /// the burst names the file it saved, once.
    /// </summary>
    [Test]
    public void TryTakeEdit_ForSeveralEventsOnOneFileInsideTheQuietWindow_ReportsOneEditNamingItOnce()
    {
        using var folder = WatchFolder.Create();
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        watch.SawChange(folder.PathOf("defs/goods.json"));
        clock.Advance(WellInsideTheWindow);
        watch.SawChange(folder.PathOf("defs/goods.json"));
        clock.Advance(WellInsideTheWindow);
        watch.SawChange(folder.PathOf("defs/goods.json"));
        clock.Advance(PastTheWindow);

        Assert.That(watch.TryTakeEdit(out var edit), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(edit.Files, Is.EqualTo(TheGoodsFile));
            Assert.That(watch.TryTakeEdit(out _), Is.False);
        });
    }

    /// <summary>
    /// A file system can lose an event or stop raising one, so when a burst ends the sizes and write times of
    /// the pack's files are compared too: a save nothing reported is still in the edit.
    /// </summary>
    [Test]
    public void TryTakeEdit_WhenTheBurstEndsAfterAFileChangedWithNoEventForIt_ReportsThatFileToo()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        folder.Write("defs/recipes.json", "[]");
        watch.SawChange(folder.PathOf("defs/goods.json"));
        clock.Advance(PastTheWindow);

        Assert.That(watch.TryTakeEdit(out var edit), Is.True);
        Assert.That(edit.Files, Is.EqualTo(BothDefFiles));
    }

    /// <summary>
    /// The files that were already there when the watch started are the edit's baseline, not its first edit:
    /// otherwise the first save of a run would name every file of the pack.
    /// </summary>
    [Test]
    public void TryTakeEdit_ForAFileUntouchedSinceTheWatchStarted_ReportsOnlyWhatChanged()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        folder.Write("defs/recipes.json", "[]");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        folder.Write("defs/recipes.json", "[1]");
        watch.SawChange(folder.PathOf("defs/recipes.json"));
        clock.Advance(PastTheWindow);

        Assert.That(watch.TryTakeEdit(out var edit), Is.True);
        Assert.That(edit.Files, Is.EqualTo(TheRecipesFile));
    }

    /// <summary>
    /// A file somebody still holds open for writing is half a save: the burst stays open rather than having
    /// the reload read a file that is not finished.
    /// </summary>
    [Test]
    public void TryTakeEdit_WhileAFileOfTheBurstIsStillOpenForWriting_ReportsNothingUntilTheWriterIsDone()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        bool reportedWhileWriting;
        using (File.Open(folder.PathOf("defs/goods.json"), FileMode.Open, FileAccess.Write, FileShare.Read))
        {
            watch.SawChange(folder.PathOf("defs/goods.json"));
            clock.Advance(PastTheWindow);
            reportedWhileWriting = watch.TryTakeEdit(out _);
        }

        clock.Advance(PastTheWindow);

        Assert.Multiple(() =>
        {
            Assert.That(reportedWhileWriting, Is.False, "the edit went out while the file was still open");
            Assert.That(watch.TryTakeEdit(out var edit), Is.True);
            Assert.That(edit.Files, Is.EqualTo(TheGoodsFile));
        });
    }

    /// <summary>
    /// The second half of a save that took longer than the quiet window belongs to the same save: while the
    /// writer has the file, its own later events extend the burst instead of making a second edit.
    /// </summary>
    [Test]
    public void TryTakeEdit_ForAWriterThatKeepsWritingPastTheQuietWindow_ReportsOneEditForTheWholeSave()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        using (File.Open(folder.PathOf("defs/goods.json"), FileMode.Open, FileAccess.Write, FileShare.Read))
        {
            watch.SawChange(folder.PathOf("defs/goods.json"));
            clock.Advance(PastTheWindow);
            Assert.That(watch.TryTakeEdit(out _), Is.False);

            // The rest of the save: more events for the same file, past the window that already went by.
            watch.SawChange(folder.PathOf("defs/goods.json"));
            clock.Advance(PastTheWindow);
            Assert.That(watch.TryTakeEdit(out _), Is.False);
        }

        clock.Advance(PastTheWindow);

        Assert.That(watch.TryTakeEdit(out var edit), Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(edit.Files, Is.EqualTo(TheGoodsFile));
            Assert.That(watch.TryTakeEdit(out _), Is.False, "the save came out as two edits");
        });
    }

    /// <summary>
    /// A writer that never lets go must not silence the watch for the rest of the run: past the wait the edit
    /// goes out anyway, and the read reports the file it could not read and keeps the content in use.
    /// </summary>
    [Test]
    public void TryTakeEdit_WhenAFileStaysOpenForWritingPastTheWait_ReportsTheEditAnyway()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        using var held = File.Open(folder.PathOf("defs/goods.json"), FileMode.Open, FileAccess.Write, FileShare.Read);
        watch.SawChange(folder.PathOf("defs/goods.json"));
        clock.Advance(PastTheWindow);
        var reportedInsideTheWait = watch.TryTakeEdit(out _);
        clock.Advance(PastTheWait);

        Assert.Multiple(() =>
        {
            Assert.That(reportedInsideTheWait, Is.False);
            Assert.That(watch.TryTakeEdit(out var edit), Is.True);
            Assert.That(edit.Files, Is.EqualTo(TheGoodsFile));
        });
    }

    /// <summary>
    /// A watcher's own thread raises its events, and a watcher the host has disposed may still have one in
    /// flight: nothing above that thread could catch what it threw, so it throws nothing.
    /// </summary>
    [Test]
    public void SawChange_AfterTheWatchWasDisposed_ThrowsNothing()
    {
        using var folder = WatchFolder.Create();
        var watch = PackWatch.Over(Pack, folder.Path, new FakeTime());
        watch.Dispose();

        Assert.That(() => watch.SawChange(folder.PathOf("defs/goods.json")), Throws.Nothing);
    }

    [Test]
    public void TryTakeEdit_AfterTheWatchWasDisposed_SaysSo()
    {
        using var folder = WatchFolder.Create();
        var watch = PackWatch.Over(Pack, folder.Path, new FakeTime());
        watch.Dispose();

        Assert.That(() => watch.TryTakeEdit(out _), Throws.TypeOf<ObjectDisposedException>());
    }

    [Test]
    public void Over_ForAFolderThatIsNotThere_SaysWhichFolderAndWhichPack()
    {
        using var folder = WatchFolder.Create();
        var missing = folder.PathOf("gone");

        Assert.That(
            () => PackWatch.Over(Pack, missing, new FakeTime()),
            Throws.TypeOf<DirectoryNotFoundException>().With.Message.Contains(missing).And.Message.Contains(Pack));
    }
}
