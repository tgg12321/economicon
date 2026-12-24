// SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;

namespace Economicon.Reports;

/// <summary>
/// The marker file of the run this process is: written when the run starts, written again whenever what a
/// report of it would hold changes, and removed when the run ends properly. A run that crashed leaves it
/// naming the report it wrote; whatever else is left in the reports folder belonged to a run that did not end
/// at all (<see cref="RunMarker"/>).
/// </summary>
/// <remarks>
/// <para>
/// Every write after the first goes on a thread of the marker's own, never the caller's: a game publishes its
/// save from wherever it writes one, which may be the frame thread, and the frame thread never touches a disk
/// (goal.md's budget). A thread of its own rather than one from the pool, because a pool that is saturated or
/// held by whatever is going wrong would leave the marker as it was, and the marker is what a run that cannot
/// report itself is reported from. Writes are coalesced - what matters is the last picture of the run, not
/// each one - so a run that publishes often still writes one marker at a time.
/// </para>
/// <para>
/// The file is made under another name and moved into place, which the operating system does as one step, so
/// a run killed as it writes leaves either the marker it had or the one it was writing, never half of one.
/// A write that cannot move it into place at all - something holds the marker open and shares it with
/// nothing - leaves the marker as it was rather than half of one, and the picture it could not write is kept
/// and tried again on every wake of the marker's own thread until the hold goes. Nothing need be published
/// after it: the last thing a run publishes is the one nothing comes after to put right.
/// </para>
/// </remarks>
internal sealed class RunMarkerFile : IDisposable
{
    /// <summary>What a marker file is called, which is how a start finds them.</summary>
    internal const string Extension = ".marker";

    /// <summary>What every file of a run's own is named for, marker and working copies alike.</summary>
    internal const string Prefix = "run-";

    /// <summary>Every marker in a folder, in a fixed order so that two starts read them the same way.</summary>
    internal const string EveryMarker = Prefix + "*" + Extension;

    // The name a marker goes under while it is being written, and the name it is moved to by the start that
    // takes it on. Neither matches EveryMarker, so no start reads one as a marker of its own.
    private const string BeingWritten = ".writing";
    private const string Claimed = ".claimed";

    // Six hex digits, as a report folder is named: two runs with one process id - this one and a run from
    // before the id was given out again - still write to files of their own.
    private const int RandomIdDigits = 6;

    // How long a write waits for a reader to let go of the marker (see ItMovesIntoPlace). Long enough for any
    // read of a file this size, and short enough that nothing is held by it to speak of.
    private static readonly TimeSpan WhileSomethingReadsIt = TimeSpan.FromMilliseconds(250);

    // How long a write the marker was held through waits before it is tried again. Short enough that what
    // the run published is in the file soon after the hold goes, and long enough that a hold nothing ever
    // lets go of costs a wake every so often rather than a thread of this PC (the owner games on it).
    private static readonly TimeSpan BeforeAHeldWriteIsTriedAgain = TimeSpan.FromMilliseconds(100);

    // How long a run that has ended waits for the marker's own thread to stop. It has at most one write left
    // to finish, and a run that ended properly is in no hurry; past this it goes without it.
    private static readonly TimeSpan UntilTheWriterStops = TimeSpan.FromSeconds(2);

    private readonly string _folder;
    private readonly string _path;
    private readonly string _beingWritten;
    private readonly Func<string, Stream> _newFile;
    private readonly Lock _writing = new();
    private readonly ManualResetEventSlim _somethingToWrite = new(initialState: false);
    private readonly Thread _writer;
    private RunMarker? _published;

    // Set while what the run published last could not be moved into place: something holds the marker open.
    // The marker's own thread keeps trying it until the hold goes, so that no picture is lost to one.
    private bool _heldOutOfTheFile;

    // Set once nothing more may be written: the run ended properly and the marker is gone, or it crashed and
    // the marker names the report it left (see ItReportedItselfIn).
    private bool _stopped;

    /// <summary>
    /// The marker of this run, under <paramref name="reportsFolder"/>. Nothing is written until the run
    /// publishes itself. <paramref name="newFile"/> is how the file is made, which a run leaves as it is.
    /// </summary>
    internal RunMarkerFile(string reportsFolder, Func<string, Stream>? newFile = null)
    {
        var id = RandomNumberGenerator.GetHexString(RandomIdDigits, lowercase: true);
        _folder = reportsFolder;
        _path = Path.Combine(
            reportsFolder,
            FormattableString.Invariant($"{Prefix}{Environment.ProcessId}-{id}{Extension}"));
        _beingWritten = _path + BeingWritten;
        _newFile = newFile ?? (path => new FileStream(path, FileMode.Create, FileAccess.Write));
        _writer = new Thread(KeepWritingWhatTheRunPublishes)
        {
            Name = "Crash marker",

            // A background thread: a run that is over never waits for this one, and a run that was killed
            // never gets the chance to.
            IsBackground = true,
        };
        _writer.Start();
    }

    /// <summary>
    /// Every marker in <paramref name="reportsFolder"/>, oldest name first, or none at all where the folder
    /// is not there or cannot be read: a run must start on a machine where nothing can be written.
    /// </summary>
    internal static string[] In(string reportsFolder)
    {
        try
        {
            // Checked again here: Windows matches a pattern against a file's short name as well as its long
            // one, where "*.marker" can take in the file a marker is written under before it is moved
            // into place.
            var markers = Directory.GetFiles(reportsFolder, EveryMarker, SearchOption.TopDirectoryOnly)
                .Where(path => path.EndsWith(Extension, StringComparison.Ordinal))
                .ToArray();
            Array.Sort(markers, StringComparer.Ordinal);
            return markers;
        }
        catch (Exception)
        {
            // The top of one look at a folder: no folder yet - the first run on this machine - or one this
            // process may not read. Either way there is nothing to report and the run goes on (see Write).
            return [];
        }
    }

    /// <summary>
    /// Takes <paramref name="marker"/> on, so that only one start reports the run it belongs to: the file is
    /// moved aside, which the operating system lets one caller win. Answers where it was moved to, or none
    /// where another start got there first.
    /// </summary>
    internal static string? Claim(string marker)
    {
        var claimed = marker + Claimed;
        try
        {
            // Not overwrite: a claim that is already there belongs to a start that is reporting this run.
            File.Move(marker, claimed);
            return claimed;
        }
        catch (Exception)
        {
            // The top of one claim: another start moved it first, or it cannot be moved at all. Neither is
            // this start's to report.
            return null;
        }
    }

    /// <summary>
    /// Whether <paramref name="name"/> is a file of a run's own: the marker, the copy one is written under,
    /// or the one a start claimed. These are the engine's working files, and a start counts none of them
    /// among the things in the reports folder it did not write (<see cref="ReportsInTheFolder"/>).
    /// </summary>
    internal static bool IsOne(string name) =>
        name.StartsWith(Prefix, StringComparison.Ordinal)
        && name.Contains(Extension, StringComparison.Ordinal);

    /// <summary>Deletes <paramref name="path"/> if it is still there, and says nothing if it will not go.</summary>
    internal static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception)
        {
            // The top of one deletion: a file held open or a folder that has gone. A marker that will not go
            // is read again by the next start, which finds its run reported already and claims nothing.
            return;
        }
    }

    /// <summary>
    /// Writes the marker for <paramref name="run"/> now, on this thread. A run does this once, as it starts,
    /// so that a kill a moment later still finds a marker.
    /// </summary>
    internal void Write(CrashedRun run, string? logFile)
    {
        Volatile.Write(ref _published, RunMarker.OfThisRun(run, logFile));
        WriteWhatWasPublishedLast();
        if (Volatile.Read(ref _heldOutOfTheFile))
        {
            // Held out of the file on the run's own thread: the marker's own thread takes it from here, so
            // that a run whose first write was refused goes on and still comes to have left a marker.
            _somethingToWrite.Set();
        }
    }

    /// <summary>
    /// Hands over what a report of <paramref name="run"/> would hold now. The file is written on a thread
    /// from the pool, so that nothing a frame does ever waits on a disk (see the remarks).
    /// </summary>
    internal void Publish(CrashedRun run, string? logFile)
    {
        if (Volatile.Read(ref _stopped))
        {
            // The run has ended or reported itself: there is no marker to keep up to date any more.
            return;
        }

        Volatile.Write(ref _published, RunMarker.OfThisRun(run, logFile));
        _somethingToWrite.Set();
    }

    /// <summary>
    /// Writes the marker one last time, naming <paramref name="report"/> as the folder the run's own crash
    /// report went in, and stops writing it for good: the run crashed and reported itself, so what is left
    /// tells the next start to offer that report rather than write a second one from the marker. On the
    /// caller's thread, as <see cref="Write"/> is - the process ends the moment this returns.
    /// </summary>
    internal void ItReportedItselfIn(CrashedRun run, string? logFile, string report)
    {
        lock (_writing)
        {
            if (_stopped)
            {
                return;
            }

            // The written picture and the stop go together under the one lock: the marker's own thread holds
            // a picture of the run from before the crash, and putting that back after this would send the
            // next start to write a second report of a run that reported itself.
            var marker = RunMarker.OfThisRun(run, logFile) with { Report = report };
            Volatile.Write(ref _published, marker);
            WriteToTheFile(marker);
            _stopped = true;
        }

        // Ends the writer, as Remove does: it sees that nothing more is to be written and stops.
        _somethingToWrite.Set();
    }

    /// <summary>
    /// Takes the marker away for good: the run ended properly, so there is nothing for a later start to
    /// notice.
    /// </summary>
    internal void Remove()
    {
        lock (_writing)
        {
            _stopped = true;
            Delete(_path);
            Delete(_beingWritten);
        }

        // Ends the writer: it sees that the marker is gone and writes nothing more, so nothing can put the
        // file back after this.
        _somethingToWrite.Set();
    }

    // A file that something else has open cannot be replaced, whatever it allows, and what has it open is a
    // reader: a start looking for runs that did not end, or a tool. That is a moment's read, so the write
    // waits it out rather than losing what it had to say - the last thing a run publishes is the one nothing
    // comes after to put right.
    private bool ItMovesIntoPlace()
    {
        try
        {
            File.Move(_beingWritten, _path, overwrite: true);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            // What Windows answers where a reader has the marker open: the name cannot be given to another
            // file while anything holds the one it names.
            return false;
        }
    }

    /// <summary>
    /// Takes the marker's name away and moves the new one into it, for a reader that will not let go. Between
    /// the two there is no marker at all for a moment, and a run killed in that moment goes unnoticed; what it
    /// buys is that a run which is not killed then is reported from what it last published, rather than from
    /// whatever it had published before something started reading. A reader that holds the file without
    /// allowing that either keeps the marker as it was.
    /// </summary>
    private bool ItTakesTheNameAndMovesIntoPlace()
    {
        try
        {
            File.Delete(_path);
            File.Move(_beingWritten, _path);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Takes the marker away and ends the thread that writes it, which a run does when it ends properly.
    /// </summary>
    public void Dispose()
    {
        Remove();
        _writer.Join(UntilTheWriterStops);
        _somethingToWrite.Dispose();
    }

    private void KeepWritingWhatTheRunPublishes()
    {
        try
        {
            while (!Volatile.Read(ref _stopped))
            {
                // A picture a hold kept out of the file waits for the hold rather than for the run to
                // publish again, which it may never do.
                _somethingToWrite.Wait(
                    Volatile.Read(ref _heldOutOfTheFile)
                        ? BeforeAHeldWriteIsTriedAgain
                        : Timeout.InfiniteTimeSpan);

                // Cleared before the picture is read, so that a run publishing while this one writes is
                // written after it and the last picture of the run always reaches the file.
                _somethingToWrite.Reset();
                WriteWhatWasPublishedLast();
            }
        }
        catch (Exception)
        {
            // The top of the marker's own thread. Nothing that happens here may reach the runtime: this
            // thread exists so that a run which cannot report itself is reported by the next start, and an
            // error of its own taking the run down would be the opposite of that.
            return;
        }
    }

    private void WriteWhatWasPublishedLast()
    {
        lock (_writing)
        {
            if (!_stopped && Volatile.Read(ref _published) is { } marker)
            {
                WriteToTheFile(marker);
            }
        }
    }

    // One marker to the file, under another name and moved into place. The caller holds _writing, and hands
    // over the marker rather than leaving this to read what was published: a run publishing as this writes
    // must not change what is being written halfway through.
    private void WriteToTheFile(RunMarker marker)
    {
        try
        {
            Directory.CreateDirectory(_folder);
            using (var file = _newFile(_beingWritten))
            {
                marker.RenderTo(file);
            }

            var inPlace = SpinWait.SpinUntil(ItMovesIntoPlace, WhileSomethingReadsIt)
                || ItTakesTheNameAndMovesIntoPlace();
            Volatile.Write(ref _heldOutOfTheFile, !inPlace);
            if (!inPlace)
            {
                Delete(_beingWritten);
            }
        }
        catch (Exception)
        {
            // The top of one marker's write: a folder that cannot be made, a disk with nothing left on
            // it. A run has to start where nothing can be written - its report says so when it crashes -
            // so the cost of this is that such a run's kill goes unnoticed, never the run itself. Nothing
            // here is tried again: a disk that refused the write will refuse it the same way, and a run on
            // one would wake the marker's own thread for the whole of its life to no end.
            Volatile.Write(ref _heldOutOfTheFile, false);
            Delete(_beingWritten);
        }
    }
}
