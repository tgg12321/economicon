// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Reports;

/// <summary>
/// The folder one moment report is written into: the picture of the frame the player was looking at, the
/// save of the state behind it, the run's recent log, and the manifest that says what each of them came to
/// (docs/formats/moment-report-file.md).
/// </summary>
/// <remarks>
/// <para>
/// A report is begun before anything is collected for it, because the folder is where the picture and the
/// save are written and nothing in a report may name a path outside it. The collectors write to
/// <see cref="Picture"/>, <see cref="Save"/> and <see cref="Log"/>, each on a thread of its own, and hand
/// over what became of each; <see cref="Finish"/> writes the manifest last and whole, so that a folder
/// holding one is a report that was finished (<see cref="FileName"/>).
/// </para>
/// <para>
/// A moment report sits in the same reports folder as a crash report, under a name of its own kind
/// (<see cref="ReportKind"/>), and goes through the same filter for the text a report may never carry, so
/// that whoever reads reports reads both the same way.
/// </para>
/// </remarks>
public sealed class MomentReport
{
    /// <summary>
    /// The manifest, at the top of the report folder. It is written last, after every piece of evidence is
    /// closed, so that a folder holding one is a report that was finished: a reader that finds none knows
    /// the request never completed and must not list it as a report.
    /// </summary>
    public const string FileName = "moment.json";

    /// <summary>The picture of the frame the request selected, beside the manifest.</summary>
    public const string PictureFileName = "picture.png";

    /// <summary>The save of the state behind that frame, in the engine's own save format.</summary>
    public const string SaveFileName = "save.esav";

    /// <summary>
    /// The run's recent log lines, in the JSON Lines a run's own log is written in, so that every tool that
    /// reads a log reads this one too. The same name a crash report's log goes under.
    /// </summary>
    public const string LogFileName = "log.jsonl";

    /// <summary>
    /// The most UTF-16 units a note may be, which is what the note box holds
    /// (<c>Economicon.UI.EditableText.MostCharactersAFieldHolds</c>): a note is a sentence about what just
    /// happened, and the evidence beside it is what says the rest.
    /// </summary>
    public const int MostNoteCharacters = 256;

    /// <summary>What a report says of a save no simulation handed a copy over for.</summary>
    private const string NothingWasCopied = "the simulation copied nothing for this report";

    /// <summary>What a report says of lines a thread that was still logging held past the report's wait.</summary>
    private const string TookTooLong = "it took longer than a report may spend on it";

    private readonly Func<string, Stream> _newFileInTheReport;
    private readonly PrivateText _private;

    private MomentReport(string folder, Func<string, Stream> newFileInTheReport, PrivateText privateText)
    {
        Folder = folder;
        Id = Path.GetFileName(folder);
        _newFileInTheReport = newFileInTheReport;
        _private = privateText;
    }

    /// <summary>The report's own id, which is its folder's name and what every reader names it by.</summary>
    public string Id { get; }

    /// <summary>The folder this report owns, as a full path.</summary>
    public string Folder { get; }

    /// <summary>Where a collector writes the picture of the selected frame.</summary>
    public string Picture => Path.Combine(Folder, PictureFileName);

    /// <summary>Where a collector writes the save of the copied state.</summary>
    public string Save => Path.Combine(Folder, SaveFileName);

    /// <summary>Where a collector writes the run's recent log lines.</summary>
    public string Log => Path.Combine(Folder, LogFileName);

    /// <summary>
    /// Makes a folder for one moment report under <paramref name="reportsFolder"/>, stamped from
    /// <paramref name="time"/>, and answers the report to collect evidence into.
    /// </summary>
    /// <exception cref="IOException">The folder cannot be made.</exception>
    public static MomentReport Begun(string reportsFolder, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reportsFolder);
        ArgumentNullException.ThrowIfNull(time);

        return Begun(reportsFolder, time, PrivateText.OfThisMachine());
    }

    /// <summary>
    /// Writes the state the simulation copied at a boundary of its own as the report's save, and answers
    /// what became of it. Run on the thread the host keeps for a report: the compressing and the file are
    /// the whole cost of a save, and no tick and no frame waits for either.
    /// </summary>
    /// <remarks>
    /// The save is not filtered for private text as the manifest and the log are: it is the engine's own
    /// binary format, holding a world's stores and the ids of the content it was built from, where a
    /// replacement would both find nothing to replace and leave a save no load could read
    /// (<see cref="PrivateText"/>).
    /// </remarks>
    public SaveOfTheMoment TheSaveWritten(StateOfTheMoment state)
    {
        if (state.Write is not { } write)
        {
            return new SaveOfTheMoment(state.Tick, state.NotCopied ?? NothingWasCopied);
        }

        try
        {
            using (var file = _newFileInTheReport(Save))
            {
                write(file);
            }

            return new SaveOfTheMoment(state.Tick, NotWritten: null);
        }
        catch (Exception failed)
        {
            // The top of the save's own step: a disk with nothing left on it, a store whose writing threw.
            // Half a save is not a save, so it goes, and the moment is still worth the rest of its evidence.
            Delete(Save);
            return new SaveOfTheMoment(state.Tick, failed.Message);
        }
    }

    /// <summary>
    /// Writes the lines the run kept in memory beside the manifest, and answers what became of them. The
    /// lines are taken from the ring as it stands: nothing flushes the log's own writer thread and nothing
    /// waits for it, so a report never depends on a thread that is still logging.
    /// </summary>
    /// <param name="recentLog">The ring the run's log appends to.</param>
    /// <param name="wait">
    /// How long to wait for a thread that holds the ring for its own line's copy. Past it the lines are
    /// given up: they are evidence, never a reason for the report to be late or missing.
    /// </param>
    public RecentLogCopy TheRecentLogWritten(RecentLines recentLog, TimeSpan wait)
    {
        ArgumentNullException.ThrowIfNull(recentLog);

        try
        {
            RecentLinesKept? kept;
            using (var file = new WithoutPrivateText(_newFileInTheReport(Log), _private))
            {
                kept = recentLog.TryCopyTo(file, wait);
            }

            if (kept is not { } lines)
            {
                Delete(Log);
                return new RecentLogCopy(Kept: null, TookTooLong);
            }

            return new RecentLogCopy(lines, NotWritten: null);
        }
        catch (Exception failed)
        {
            // The top of the log's own step, as a crash report's is: a disk with nothing left on it, a
            // folder that has gone. The log costs its own lines and the report is still worth writing.
            Delete(Log);
            return new RecentLogCopy(Kept: null, failed.Message);
        }
    }

    /// <summary>
    /// Writes the manifest, which finishes the report. Every piece of evidence must be closed before this is
    /// called: the manifest says what each came to, and its presence says the report is complete.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The note is longer than <see cref="MostNoteCharacters"/>, which no note box can have produced.
    /// </exception>
    /// <exception cref="IOException">The manifest cannot be written, and no half of one is left behind.</exception>
    public void Finish(MomentEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        if (evidence.Note.Length > MostNoteCharacters)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"A note is at most {MostNoteCharacters} characters, and this one is {evidence.Note.Length}."),
                nameof(evidence));
        }

        using var manifest = new MomentManifest(_private);
        WriteTheManifest(manifest.Render(
            evidence,
            new FilesInTheReport(BytesOf(Picture), BytesOf(Save), BytesOf(Log))));
    }

    // The whole folder of a request that was cancelled or that failed, so that nothing of it is left for a
    // reader to find. A folder that will not go stays where it is: it holds no manifest, so no reader counts
    // it as a report, and the next start removes it with the oldest (ReportsInTheFolder).
    internal void Remove()
    {
        try
        {
            Directory.Delete(Folder, recursive: true);
        }
        catch (IOException)
        {
            // A folder somebody is reading, or one on a disk that has stopped answering. Giving a request up
            // must not fail over the tidying it does on the way.
            return;
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }
    }

    // Whatever a capture that failed left of the picture file. A failed piece of evidence leaves nothing
    // behind, as a failed save does (see TheSaveWritten).
    internal void RemoveTheFailedPicture() => Delete(Picture);

    /// <summary>
    /// One report filtered by <paramref name="privateText"/> rather than by a filter of its own, which is how
    /// a run's reports all know the secrets that run handed over (<see cref="MomentRequests"/>).
    /// </summary>
    internal static MomentReport Begun(string reportsFolder, TimeProvider time, PrivateText privateText) =>
        // CreateNew, not Create: a file of this name that is somehow already there belongs to a report nobody
        // has read yet, and failing to write this one is better than losing that.
        Begun(
            reportsFolder,
            time,
            path => new FileStream(path, FileMode.CreateNew, FileAccess.Write),
            privateText);

    // The seam the tests write a report through: no real file system can be made to refuse every write on
    // every system the engine builds for, and a manifest left half-written is the one failure that would
    // make an unfinished report read as a finished one (see FileName).
    internal static MomentReport Begun(
        string reportsFolder, TimeProvider time, Func<string, Stream> newFileInTheReport) =>
        Begun(reportsFolder, time, newFileInTheReport, PrivateText.OfThisMachine());

    internal static MomentReport Begun(
        string reportsFolder,
        TimeProvider time,
        Func<string, Stream> newFileInTheReport,
        PrivateText privateText) =>
        new(
            Directory.CreateDirectory(
                Path.Combine(reportsFolder, ReportFolderName.Of(ReportKind.Moment, time.GetUtcNow()))).FullName,
            newFileInTheReport,
            privateText);

    private void WriteTheManifest(ReadOnlySpan<byte> manifest)
    {
        var path = Path.Combine(Folder, FileName);
        try
        {
            using var file = _newFileInTheReport(path);
            file.Write(manifest);
        }
        catch (Exception)
        {
            // Half a manifest must not stay: a folder holding one is a report that was finished, so a reader
            // would read a report that is not there. The caller is told either way.
            Delete(path);
            throw;
        }
    }

    // What a file of the report came to, read back rather than counted as it was written: what a report says
    // about its own files is what a reader will find in them. A file no collector wrote is no file at all.
    private static long BytesOf(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists ? file.Length : 0;
        }
        catch (IOException)
        {
            return 0;
        }
    }

    // A half-written manifest left where the write failed. Nothing is left to do about one that will not go:
    // the caller is told the report failed, and the next start removes the folder as litter.
    private static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
            return;
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }
    }
}
