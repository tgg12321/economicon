// SPDX-License-Identifier: AGPL-3.0-only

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

        // CreateNew, not Create: a file of this name that is somehow already there belongs to a report
        // nobody has read yet, and failing to write this one is better than losing that.
        return Begun(
            reportsFolder, time, path => new FileStream(path, FileMode.CreateNew, FileAccess.Write));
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

    // The seam the tests write a report through: no real file system can be made to refuse every write on
    // every system the engine builds for, and a manifest left half-written is the one failure that would
    // make an unfinished report read as a finished one (see FileName).
    internal static MomentReport Begun(
        string reportsFolder, TimeProvider time, Func<string, Stream> newFileInTheReport) =>
        new(
            Directory.CreateDirectory(
                Path.Combine(reportsFolder, ReportFolderName.Of(ReportKind.Moment, time.GetUtcNow()))).FullName,
            newFileInTheReport,
            PrivateText.OfThisMachine());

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
