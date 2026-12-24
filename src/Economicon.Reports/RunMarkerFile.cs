// SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;

namespace Economicon.Reports;

/// <summary>
/// The marker file of the run this process is: written when the run starts, written again whenever what a
/// report of it would hold changes, and removed when the run ends properly or leaves a report of its own.
/// Whatever is left in the reports folder afterwards belonged to a run that did not end (<see cref="RunMarker"/>).
/// </summary>
/// <remarks>
/// <para>
/// Every write after the first goes on a thread from the pool, never the caller's: a game publishes its save
/// from wherever it writes one, which may be the frame thread, and the frame thread never touches a disk
/// (goal.md's budget). Writes are coalesced - what matters is the last picture of the run, not each one - so
/// a run that publishes often still writes at most one marker at a time.
/// </para>
/// <para>
/// The file is made under another name and moved into place, which the operating system does as one step, so
/// a run killed as it writes leaves either the marker it had or the one it was writing, never half of one.
/// A write that cannot move it into place at all - something held the marker open longer than a read of it
/// takes - leaves the marker as it was rather than half of one, and what the run published then reaches the
/// file with the next thing it publishes.
/// </para>
/// </remarks>
internal sealed class RunMarkerFile : IDisposable, IThreadPoolWorkItem
{
    /// <summary>What a marker file is called, which is how a start finds them.</summary>
    internal const string Extension = ".marker";

    /// <summary>Every marker in a folder, in a fixed order so that two starts read them the same way.</summary>
    internal const string EveryMarker = "run-*" + Extension;

    // The name a marker goes under while it is being written, and the name it is moved to by the start that
    // takes it on. Neither matches EveryMarker, so no start reads one as a marker of its own.
    private const string BeingWritten = ".writing";
    private const string Claimed = ".claimed";

    // Six hex digits, as a report folder is named: two runs with one process id - this one and a run from
    // before the id was given out again - still write to files of their own.
    private const int RandomIdDigits = 6;

    // How long a write waits for a reader to let go of the marker (see ItMovesIntoPlace). Long enough for any
    // read of a file this size, and short enough that a pool thread is never held by it to speak of.
    private static readonly TimeSpan WhileSomethingReadsIt = TimeSpan.FromMilliseconds(250);

    private readonly string _folder;
    private readonly string _path;
    private readonly string _beingWritten;
    private readonly Func<string, Stream> _newFile;
    private readonly Lock _writing = new();
    private RunMarker? _published;
    private int _queued;
    private bool _removed;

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
            FormattableString.Invariant($"run-{Environment.ProcessId}-{id}{Extension}"));
        _beingWritten = _path + BeingWritten;
        _newFile = newFile ?? (path => new FileStream(path, FileMode.Create, FileAccess.Write));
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
    }

    /// <summary>
    /// Hands over what a report of <paramref name="run"/> would hold now. The file is written on a thread
    /// from the pool, so that nothing a frame does ever waits on a disk (see the remarks).
    /// </summary>
    internal void Publish(CrashedRun run, string? logFile)
    {
        Volatile.Write(ref _published, RunMarker.OfThisRun(run, logFile));
        if (Interlocked.Exchange(ref _queued, 1) == 0)
        {
            ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false);
        }
    }

    /// <summary>
    /// Takes the marker away for good: the run ended properly, or it crashed and left a report of its own,
    /// so there is nothing for a later start to notice.
    /// </summary>
    internal void Remove()
    {
        lock (_writing)
        {
            _removed = true;
            Delete(_path);
            Delete(_beingWritten);
        }
    }

    // A file that something else has open cannot be replaced, and what has it open is a reader: a start
    // looking for runs that did not end, or a tool. That is a moment's read, so the write waits it out rather
    // than losing what it had to say - the last thing a run publishes is the one nothing comes after to fix.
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
    }

    void IThreadPoolWorkItem.Execute()
    {
        // Cleared before the write, so that a run publishing while this one writes queues another and the
        // last picture of the run always reaches the file.
        Volatile.Write(ref _queued, 0);
        WriteWhatWasPublishedLast();
    }

    public void Dispose() => Remove();

    private void WriteWhatWasPublishedLast()
    {
        lock (_writing)
        {
            if (_removed || Volatile.Read(ref _published) is not { } marker)
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(_folder);
                using (var file = _newFile(_beingWritten))
                {
                    marker.RenderTo(file);
                }

                if (!SpinWait.SpinUntil(ItMovesIntoPlace, WhileSomethingReadsIt))
                {
                    Delete(_beingWritten);
                }
            }
            catch (Exception)
            {
                // The top of one marker's write: a folder that cannot be made, a disk with nothing left on
                // it. A run has to start where nothing can be written - its report says so when it crashes -
                // so the cost of this is that such a run's kill goes unnoticed, never the run itself.
                Delete(_beingWritten);
            }
        }
    }
}
