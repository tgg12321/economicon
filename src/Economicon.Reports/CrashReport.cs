// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using Economicon.Core;

namespace Economicon.Reports;

/// <summary>
/// The folder a crash leaves behind: the run's most recent log, a copy of the commands it was recording, and
/// the manifest that says what each of them came to. Each crash gets a folder of its own under the reports
/// folder, so nothing a run left is ever written over.
/// </summary>
/// <remarks>
/// <para>
/// One of these is made when the guard is installed, while the process is still well, and it holds the
/// reports folder and the manifest it will render (<see cref="CrashManifest"/>).
/// </para>
/// <para>
/// Each piece of evidence has its own share of the report's time limit (<see cref="ReportTimeLimit"/>) and
/// its own failure: one that cannot be written, or that takes longer than its share, costs its own line of
/// the manifest and never the report (goal.md). The manifest is written last and whole, from the buffer the
/// rendering filled, so a folder holding one is a report that was finished.
/// </para>
/// </remarks>
internal sealed class CrashReport : IDisposable
{
    /// <summary>
    /// The manifest, at the top of the report folder. It is written last, after every other piece of
    /// evidence, so that a folder holding one is a report that was finished: a reader that finds none knows
    /// the run died before it could say what it had left.
    /// </summary>
    internal const string FileName = "crash.json";

    /// <summary>
    /// The run's most recent log lines, beside the manifest, in the JSON Lines a run's own log is written in,
    /// so that every tool that reads a log reads this one too.
    /// </summary>
    internal const string LogFileName = "log.jsonl";

    /// <summary>
    /// A copy of the command log of a run that was recording, under the name a run folder keeps it under
    /// (<c>Economicon.Cli.RunFiles</c>): a report holds its own copy, so that it can be moved or sent whole
    /// and the run folder it came from can go.
    /// </summary>
    internal const string CommandLogFileName = "commands.ecmd";

    /// <summary>What every report folder's name starts with, and nothing else in the reports folder does.</summary>
    private const string FolderPrefix = "crash-";

    /// <summary>When the report was written, in its folder's name: fixed width, so names sort oldest first.</summary>
    private const string FolderStamp = "yyyyMMdd-HHmmss";

    // Six hex digits, as a run folder is named (Economicon.Cli.RunFolder): two crashes in the same second -
    // this process's and another's - still get folders of their own, with nothing for them to agree on.
    private const int RandomIdDigits = 6;

    /// <summary>
    /// How much of the log file of a run that did not end is copied into its report. A run's own ring keeps
    /// the last few thousand lines in memory; this is the same order of evidence taken from the end of the
    /// file instead, and small enough that a report stays a thing the owner can send on.
    /// </summary>
    private const int LogBytesKept = 256 * 1024;

    /// <summary>What the manifest says where a step was abandoned for taking longer than its share.</summary>
    internal const string TookTooLong = "it took longer than a report may spend on it";

    private readonly string _reportsFolder;
    private readonly TimeProvider _time;
    private readonly RecentLines? _recentLog;
    private readonly ReportTimeLimit _limit;
    private readonly Func<string, Stream> _newFileInTheReport;
    private readonly PrivateText _private;
    private readonly CrashManifest _manifest;

    /// <summary>
    /// Takes everything a report needs that a dying process cannot be asked for.
    /// <paramref name="reportsFolder"/> is where each crash gets a folder of its own, made when one is
    /// needed; <paramref name="tickReached"/> is asked, as the report is written, for the tick the simulation
    /// had reached.
    /// </summary>
    internal CrashReport(
        string reportsFolder,
        TimeProvider time,
        Func<long> tickReached,
        RecentLines? recentLog,
        ReportTimeLimit limit,
        Func<string, Stream>? newFileInTheReport = null)
    {
        _reportsFolder = reportsFolder;
        _time = time;
        _recentLog = recentLog;
        _limit = limit;

        // The one boundary a report cannot be trusted to have. A disk with nothing left on it refuses every
        // write and is one of the cases the goal names, and no real file system can be made to do that on
        // every system the engine builds for. CreateNew, not Create: a file of this name that is somehow
        // already there belongs to a crash somebody has not read yet, and failing to write this one is
        // better than losing that. A run leaves this as it is.
        _newFileInTheReport = newFileInTheReport
            ?? (path => new FileStream(path, FileMode.CreateNew, FileAccess.Write));

        // Read while the process is still well, as the machine's own facts are: a report must not have to
        // ask the operating system anything (PrivateText).
        _private = PrivateText.OfThisMachine();
        _manifest = new CrashManifest(tickReached, _private);
    }

    /// <summary>
    /// Keeps <paramref name="secret"/> out of every report from now on: a run hands over the token its
    /// control listener is guarded with, or anything else it holds that a report must not carry.
    /// </summary>
    internal void KeepOut(string secret) => _private.AlsoNever(secret);

    /// <summary>
    /// Writes one report under the reports folder and answers the folder it made.
    /// </summary>
    /// <exception cref="IOException">The folder cannot be made or written in.</exception>
    internal string Write(CrashedRun run, string thread, Exception error)
    {
        var folder = NewFolder();

        // The evidence first and the manifest last, so that the manifest can say what each piece came to and
        // its presence means the report was finished (see FileName).
        var log = WriteTheRecentLog(folder);
        var commands = CopyTheCommandLog(folder, run.CommandLog);
        var mods = ModsOwnLines.Of(run.Mods, _limit.ModLines);
        WriteTheManifest(folder, _manifest.Render(run, thread, error, log, commands, mods));
        return folder;
    }

    /// <summary>
    /// Writes one report for a run that did not end properly, from the marker that run left behind, and
    /// answers the folder it made. The run itself is long gone, so its evidence is what is on disk: what the
    /// marker holds, and the end of the log file the run was writing.
    /// </summary>
    /// <exception cref="IOException">The folder cannot be made or written in.</exception>
    internal string WriteForARunThatDidNotEnd(RunMarker marker)
    {
        var folder = NewFolder();
        var log = CopyTheEndOfTheRunsLog(folder, marker.LogFile);
        WriteTheManifest(folder, _manifest.RenderForARunThatDidNotEnd(marker, log));
        return folder;
    }

    public void Dispose() => _manifest.Dispose();

    /// <summary>
    /// Whether <paramref name="folderName"/> is the name of a folder this engine wrote a report in, which is
    /// what a start may remove when there are more reports than are kept
    /// (<see cref="ReportsInTheFolder"/>). The name alone says so, and not the manifest inside it: a run that
    /// died before it could finish its report left a folder of this engine's all the same, and that is
    /// exactly the litter worth removing.
    /// </summary>
    internal static bool IsAReportFolder(string folderName) =>
        folderName.Length == FolderPrefix.Length + FolderStamp.Length + 1 + RandomIdDigits
        && folderName.StartsWith(FolderPrefix, StringComparison.Ordinal)
        && NothingButAStampAndAnId(folderName.AsSpan(FolderPrefix.Length));

    /// <summary>
    /// When the report in a folder of <paramref name="folderName"/> was written, from the stamp this engine
    /// put in that name, or none where the name is not one this engine gave: a report holds no other record
    /// of its own time, and a folder renamed by hand no longer carries one (<see cref="ReportOnDisk"/>).
    /// </summary>
    internal static DateTimeOffset? WhenItWasWritten(string folderName) =>
        IsAReportFolder(folderName)
        && DateTimeOffset.TryParseExact(
            folderName.AsSpan(FolderPrefix.Length, FolderStamp.Length),
            FolderStamp,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var written)
            ? written
            : null;

    // What this engine puts after the prefix: digits, the hexadecimal letters of the id, and the two
    // separators. A folder named in any other way is not one of ours to remove.
    private static bool NothingButAStampAndAnId(ReadOnlySpan<char> rest)
    {
        foreach (var letter in rest)
        {
            if (!char.IsAsciiDigit(letter) && !char.IsAsciiHexDigitLower(letter) && letter != '-')
            {
                return false;
            }
        }

        return true;
    }

    private string NewFolder()
    {
        var stamped = _time.GetUtcNow().ToString(FolderStamp, CultureInfo.InvariantCulture);
        var id = FolderPrefix
            + stamped
            + "-"
            + RandomNumberGenerator.GetHexString(RandomIdDigits, lowercase: true);
        return Directory.CreateDirectory(Path.Combine(_reportsFolder, id)).FullName;
    }

    private void WriteTheManifest(string folder, ReadOnlySpan<byte> manifest)
    {
        var path = Path.Combine(folder, FileName);
        try
        {
            using var file = _newFileInTheReport(path);
            file.Write(manifest);
        }
        catch (Exception)
        {
            // Half a manifest must not stay: a folder holding one is a report that was finished (see
            // FileName), so a reader would read a report that is not there. The caller is told either way.
            Delete(path);
            throw;
        }
    }

    /// <summary>
    /// The end of the log file the run was writing, copied beside the manifest. A run that was killed left
    /// nothing in memory, so its own log file is the only log its report can hold; only the end of it,
    /// because a long run's log is far larger than anything a report should carry, and cut at a line so that
    /// every tool that reads a log reads this one too.
    /// </summary>
    private LogTailCopy? CopyTheEndOfTheRunsLog(string folder, string? logFile)
    {
        if (logFile is null)
        {
            return null;
        }

        var path = Path.Combine(folder, LogFileName);
        try
        {
            // Shared for writing: another run of the same game may be writing that log right now.
            using var from = new FileStream(
                logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var end = TheEndOf(from);
            using (var to = new WithoutPrivateText(_newFileInTheReport(path), _private))
            {
                to.Write(end);
            }

            // What the file holds, which is what a reader of the report sees: a path or a name the run had
            // logged is shorter or longer once it is replaced.
            return new LogTailCopy(FileLength(path), NotWritten: null);
        }
        catch (Exception failed)
        {
            // The top of the log's own step: a log the run never wrote, one that has since gone, or a disk
            // with nothing left on it. The log costs its own lines and the report is still worth writing.
            Delete(path);
            return new LogTailCopy(Bytes: 0, failed.Message);
        }
    }

    // Whole lines only: a read that starts in the middle of the file starts in the middle of a line, and half
    // a line of JSON is one no reader of the log can parse.
    private static ReadOnlySpan<byte> TheEndOf(FileStream log)
    {
        var length = log.Length;
        var take = (int)Math.Min(length, LogBytesKept);
        log.Seek(length - take, SeekOrigin.Begin);
        var read = new byte[take];
        log.ReadExactly(read);

        if (take == length)
        {
            return read;
        }

        var firstWholeLine = Array.IndexOf(read, (byte)'\n') + 1;
        return firstWholeLine > 0 ? read.AsSpan(firstWholeLine) : default;
    }

    /// <summary>
    /// The lines the run's log kept in memory, written beside the manifest. None at all where the run kept
    /// none; otherwise the lines or the reason they are not here - a thread that is still logging held the
    /// ring for longer than the report may wait, or the file would not be written. The lines are evidence,
    /// never a reason for the report itself to be late or missing (goal.md).
    /// </summary>
    private RecentLogCopy? WriteTheRecentLog(string folder)
    {
        if (_recentLog is null)
        {
            return null;
        }

        var path = Path.Combine(folder, LogFileName);
        try
        {
            RecentLinesKept? kept;
            using (var file = new WithoutPrivateText(_newFileInTheReport(path), _private))
            {
                kept = _recentLog.TryCopyTo(file, _limit.RecentLog);
            }

            if (kept is not { } lines)
            {
                Delete(path);
                return new RecentLogCopy(Kept: null, TookTooLong);
            }

            return new RecentLogCopy(lines, NotWritten: null);
        }
        catch (Exception failed)
        {
            // The top of the log's own step: a disk with nothing left on it, a folder that has gone - the
            // log costs its own lines and the report is still worth writing (see FileName).
            Delete(path);
            return new RecentLogCopy(Kept: null, failed.Message);
        }
    }

    /// <summary>
    /// The commands the run recorded, copied into the report so that a replay can reach the same error. It
    /// runs on a thread of its own with its own share of the limit: the flush is the run's own code and may
    /// wait on a writer that will never run again, and the file may be large. Past its share the commands
    /// are given up and the manifest says so, which is what a reader goes by - a file the abandoned thread
    /// is still writing is not one the manifest names.
    /// </summary>
    private CommandLogCopy? CopyTheCommandLog(string folder, CommandLogBeingWritten? recording)
    {
        if (recording is null)
        {
            return null;
        }

        var path = Path.Combine(folder, CommandLogFileName);
        var copy = new CommandLogCopy(Bytes: 0, TookTooLong);
        try
        {
            var copying = new Thread(() => copy = TheCommandsCopiedTo(path, recording))
            {
                Name = "Crash report commands",
                IsBackground = true,
            };
            copying.Start();
            return copying.Join(_limit.CommandLog) ? copy : new CommandLogCopy(Bytes: 0, TookTooLong);
        }
        catch (Exception failed)
        {
            // There was not enough left to start the copy at all: no memory for a thread. The commands cost
            // the replay and never the report.
            return new CommandLogCopy(Bytes: 0, failed.Message);
        }
    }

    // The writer's buffer is put in the file first: the command that brought the run down is in it, and a
    // replay without that command stops before the failure it is meant to reach.
    private CommandLogCopy TheCommandsCopiedTo(string path, CommandLogBeingWritten recording)
    {
        try
        {
            recording.Flush();

            // Shared for writing and for deletion: the run still holds this file open, and a copy that
            // demanded the file to itself would fail on every run that was actually recording.
            using var from = new FileStream(
                recording.Path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            using (var to = new WithoutPrivateText(_newFileInTheReport(path), _private))
            {
                from.CopyTo(to);
            }

            return new CommandLogCopy(FileLength(path), NotCopied: null);
        }
        catch (Exception failed)
        {
            // The top of the commands' own thread: a command log that could not be flushed or copied - a
            // full disk, a file the run had already closed - costs the replay and not the report, and the
            // manifest says why rather than leaving a reader to guess (see FileName).
            Delete(path);
            return new CommandLogCopy(Bytes: 0, failed.Message);
        }
    }

    // What a file of the report came to, read back rather than counted as it was written: what a report says
    // about its own files is what a reader will find in them.
    private static long FileLength(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch (IOException)
        {
            return 0;
        }
    }

    // A half-copied file left where the copy failed. Nothing is left to do about one that will not go: the
    // manifest says the command log was not copied either way, and the report is still worth writing.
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
