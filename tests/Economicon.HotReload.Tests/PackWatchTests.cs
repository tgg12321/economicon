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

    /// <summary>
    /// How many edits have settled while a writer still holds a file of the burst: none where the share mode
    /// tells a writer apart, because the burst waits for it, and the save's one edit where it cannot
    /// (<see cref="PackSweep.TheShareModeTellsAWriterApart"/>). Neither system is asserted to do what the
    /// other does.
    /// </summary>
    private static readonly int EditsSettledWhileAWriterHoldsTheFile =
        PackSweep.TheShareModeTellsAWriterApart ? 0 : 1;

    /// <summary>
    /// How many edits a save that keeps writing past the quiet window comes out as: one where the burst waits
    /// for the writer, and one per piece of the save where it cannot.
    /// </summary>
    private static readonly int EditsForASaveThatOutlastsTheQuietWindow =
        PackSweep.TheShareModeTellsAWriterApart ? 1 : 2;

    private static readonly string WhatThisSystemTells =
        $"the edits that went out while the writer had the file are not what this system can tell about a "
        + $"writer (share mode tells a writer apart: {PackSweep.TheShareModeTellsAWriterApart})";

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
    [TestCase(false)]
    [TestCase(true)]
    public void TryTakeEdit_WhenTheBurstEndsAfterAFileChangedWithNoEventForIt_ReportsThatFileToo(
        bool theEventComesLate)
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);

        folder.Write("defs/recipes.json", "[]");
        watch.SawChange(folder.PathOf("defs/goods.json"));
        clock.Advance(PastTheWindow);

        if (theEventComesLate)
        {
            watch.SawChange(folder.PathOf("defs/recipes.json"));
        }

        // The watch over the real folder may report the write after all, late enough to end the burst itself.
        // The save is then two edits, by design, and the file is in the second of them.
        var edits = new List<PackEdit>();
        TakeEveryEditSettled(watch, edits);
        clock.Advance(PastTheWindow);
        TakeEveryEditSettled(watch, edits);

        Assert.That(
            edits.SelectMany(edit => edit.Files).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal), Is.EqualTo(BothDefFiles));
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
    /// What the watch believes about this system's share mode, measured against what the share mode does. The
    /// watch asks whether a file opens for reading while a writer is denied alongside, and waits for a writer
    /// only where that ask means something; a system where it means nothing must not be told it does, and a
    /// system where it does must not be told it does not.
    /// </summary>
    [Test]
    public void TheShareModeTellsAWriterApart_SaysWhatThisSystemAnswersAboutAFileHeldOpenForWriting()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        using var writing = File.Open(
            folder.PathOf("defs/goods.json"), FileMode.Open, FileAccess.Write, FileShare.Read);

        Assert.That(
            AReaderThatDeniesAWriterIsRefused(folder.PathOf("defs/goods.json")),
            Is.EqualTo(PackSweep.TheShareModeTellsAWriterApart),
            "what this system's share mode answers and what the watch believes it answers have come apart");
    }

    /// <summary>
    /// A file somebody still holds open for writing is half a save, and where the share mode tells a writer
    /// from any other holder the burst stays open rather than having the reload read a file that is not
    /// finished. Where it cannot, the edit goes out as soon as the burst is quiet and the reload reads
    /// whatever is on disk: the save is one edit naming the file on both, and when it goes out is what
    /// differs (work/m5-mod-dev-mode/questions.md, A10).
    /// </summary>
    [Test]
    public void TryTakeEdit_WhileAFileOfTheBurstIsStillOpenForWriting_ReportsTheSaveAsOneEdit()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);
        var edits = new List<PackEdit>();

        using (File.Open(folder.PathOf("defs/goods.json"), FileMode.Open, FileAccess.Write, FileShare.Read))
        {
            watch.SawChange(folder.PathOf("defs/goods.json"));
            clock.Advance(PastTheWindow);
            TakeEveryEditSettled(watch, edits);
        }

        var whileTheWriterHadIt = edits.Count;
        clock.Advance(PastTheWindow);
        TakeEveryEditSettled(watch, edits);

        Assert.Multiple(() =>
        {
            Assert.That(whileTheWriterHadIt, Is.EqualTo(EditsSettledWhileAWriterHoldsTheFile), WhatThisSystemTells);
            Assert.That(edits, Has.Count.EqualTo(1), "the save came out as other than one edit");
            Assert.That(edits.Select(edit => edit.Files), Is.All.EqualTo(TheGoodsFile));
        });
    }

    /// <summary>
    /// The second half of a save that took longer than the quiet window belongs to the same save: while the
    /// writer has the file, its own later events extend the burst instead of making a second edit. Where a
    /// writer does not show in the share mode there is nothing to hold the burst open, so that save is two
    /// edits, each naming the file, and the reload reads it again when the second arrives.
    /// </summary>
    [Test]
    public void TryTakeEdit_ForAWriterThatKeepsWritingPastTheQuietWindow_ReportsOneEditWhereAWriterShows()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);
        var edits = new List<PackEdit>();

        using (File.Open(folder.PathOf("defs/goods.json"), FileMode.Open, FileAccess.Write, FileShare.Read))
        {
            watch.SawChange(folder.PathOf("defs/goods.json"));
            clock.Advance(PastTheWindow);
            TakeEveryEditSettled(watch, edits);

            // The rest of the save: more events for the same file, past the window that already went by.
            watch.SawChange(folder.PathOf("defs/goods.json"));
            clock.Advance(PastTheWindow);
            TakeEveryEditSettled(watch, edits);
        }

        clock.Advance(PastTheWindow);
        TakeEveryEditSettled(watch, edits);

        Assert.Multiple(() =>
        {
            Assert.That(edits, Has.Count.EqualTo(EditsForASaveThatOutlastsTheQuietWindow), WhatThisSystemTells);
            Assert.That(edits.Select(edit => edit.Files), Is.All.EqualTo(TheGoodsFile));
        });
    }

    /// <summary>
    /// A writer that never lets go must not silence the watch for the rest of the run: past the wait the edit
    /// goes out anyway, and the read reports the file it could not read and keeps the content in use. Where a
    /// writer does not show in the share mode there is no wait to pass, and the same edit goes out at once.
    /// </summary>
    [Test]
    public void TryTakeEdit_WhenAFileStaysOpenForWritingPastTheWait_ReportsTheEditAnyway()
    {
        using var folder = WatchFolder.Create();
        folder.Write("defs/goods.json", "{}");
        var clock = new FakeTime();
        using var watch = PackWatch.Over(Pack, folder.Path, clock);
        var edits = new List<PackEdit>();

        using var held = File.Open(folder.PathOf("defs/goods.json"), FileMode.Open, FileAccess.Write, FileShare.Read);
        watch.SawChange(folder.PathOf("defs/goods.json"));
        clock.Advance(PastTheWindow);
        TakeEveryEditSettled(watch, edits);
        var insideTheWait = edits.Count;
        clock.Advance(PastTheWait);
        TakeEveryEditSettled(watch, edits);

        Assert.Multiple(() =>
        {
            Assert.That(insideTheWait, Is.EqualTo(EditsSettledWhileAWriterHoldsTheFile), WhatThisSystemTells);
            Assert.That(edits, Has.Count.EqualTo(1), "the writer still has the file and no edit went out");
            Assert.That(edits.Select(edit => edit.Files), Is.All.EqualTo(TheGoodsFile));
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

    /// <summary>
    /// Takes every edit the watch has settled, so a test can say what a save came out as without saying which
    /// poll reported it, which is what differs by system.
    /// </summary>
    private static void TakeEveryEditSettled(PackWatch watch, List<PackEdit> into)
    {
        while (watch.TryTakeEdit(out var edit))
        {
            into.Add(edit);
        }
    }

    /// <summary>
    /// Whether this system refuses to open a file for reading while denying a writer alongside, which is the
    /// ask the watch tells a writer apart by (PackSweep.SomebodyIsStillWriting).
    /// </summary>
    private static bool AReaderThatDeniesAWriterIsRefused(string path)
    {
        try
        {
            using var probe = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }
}
