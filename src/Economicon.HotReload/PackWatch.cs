// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.HotReload;

/// <summary>
/// Watches one content pack's folder and reports an editor's save as a single edit. A host polls
/// <see cref="TryTakeEdit"/> on its own thread; nothing of the host's runs on the file system's thread.
/// </summary>
/// <remarks>
/// The poll that finds a settled edit reads the folder itself, so it belongs on a tick or background thread
/// and not on the frame thread: measured over a thousand-file pack on a busy PC it cost 1.4 ms on average and
/// 4.1 ms at worst, against a frame of 6.9 ms (work/m5-mod-dev-mode/progress.md, T6). Every other poll, which
/// is almost all of them, reads nothing and allocates nothing.
/// </remarks>
public sealed class PackWatch : IDisposable
{
    /// <summary>
    /// How quiet the folder has to be, after the last event of a burst, before the burst is an edit. One
    /// editor-style save was measured raising six events over 1.5 ms on this machine
    /// (work/m3-hot-reload/progress.md, T1), so this is over a hundred times the spread of one save -- room
    /// for a slower editor or a virus scanner between its events -- and an eighth of the two seconds the goal
    /// allows between a save and the new content being in use.
    /// </summary>
    internal static readonly TimeSpan QuietWindow = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// How long a settled edit waits for somebody who still holds one of its files open for writing. Past it
    /// the edit goes out anyway, and the read reports the file it could not read and keeps the content in use:
    /// a writer that never lets go must not leave the watch silent for the rest of the run. Two seconds is
    /// chokidar's own default for how long it waits for a write to settle, "higher is safer and less
    /// responsive" (chokidar's README), and a save this slow has missed the one second the goal allows
    /// whatever the watch does.
    /// </summary>
    internal static readonly TimeSpan WaitForAWriterAtMost = TimeSpan.FromSeconds(2);

    private readonly Lock _gate = new();

    /// <summary>The files of the burst that is open, ordinal so an edit always names them in one order.</summary>
    private readonly SortedSet<string> _changedFiles = new(StringComparer.Ordinal);

    /// <summary>
    /// The files of an edit that went out where no sweep runs, waiting for the next sweep to make them its
    /// baseline. Until it does, the sweep still measures them against what they were before that edit.
    /// </summary>
    private readonly SortedSet<string> _coveredWithoutASweep = new(StringComparer.Ordinal);

    private readonly Queue<PackEdit> _settled = new();
    private readonly PackSweep _sweep;
    private readonly string _pack;
    private readonly string _root;
    private readonly TimeProvider _time;

    private FileSystemWatcher _watcher;
    private bool _burstIsOpen;
    private bool _wholePack;
    private bool _restartNeeded;
    private bool _wholePackCoveredWithoutASweep;
    private bool _waitingForAWriter;
    private long _waitingSince;
    private long _lastEventAt;
    private volatile bool _disposed;

    private PackWatch(string pack, string root, TimeProvider time)
    {
        _pack = pack;
        _root = root;
        _time = time;
        _sweep = new PackSweep(root);
        _watcher = StartWatching();
    }

    /// <summary>Starts watching the folder a content pack was loaded from.</summary>
    public static PackWatch Over(string pack, string root, TimeProvider time)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pack);
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        ArgumentNullException.ThrowIfNull(time);

        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException(
                $"Content pack '{pack}' cannot be watched: there is no folder at '{root}'.");
        }

        return new PackWatch(pack, Path.GetFullPath(root), time);
    }

    /// <summary>
    /// Takes the next edit whose burst has been quiet for <see cref="QuietWindow"/>, and reports whether
    /// there was one. Allocates nothing when there is not, so a host may ask once a tick.
    /// </summary>
    public bool TryTakeEdit(out PackEdit edit)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_gate)
        {
            // On the host's thread, not the file system's: a folder that cannot be watched again is an
            // exception the host sees, rather than one thrown into a callback nobody is waiting on.
            if (_restartNeeded)
            {
                _restartNeeded = false;
                _watcher.Dispose();
                _watcher = StartWatching();
            }

            if (_burstIsOpen && _time.GetElapsedTime(_lastEventAt) > QuietWindow)
            {
                TrySettleTheBurst();
            }

            return _settled.TryDequeue(out edit);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        // Outside the lock: an event already in flight takes the lock, sees the watch disposed and returns,
        // so no callback is left waiting on a lock this call holds.
        _watcher.Dispose();
    }

    /// <summary>
    /// Records a created, changed or deleted path. Runs on the file system's thread, so it does nothing
    /// beyond noting the path and the time: "Keep your event handling code as short as possible"
    /// (FileSystemWatcher documentation).
    /// </summary>
    internal void SawChange(string fullPath)
    {
        // Half the events of one editor save are changes to the folder the file sits in.
        if (Directory.Exists(fullPath))
        {
            return;
        }

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            OpenOrExtendTheBurst();
            _changedFiles.Add(_sweep.Named(fullPath));
        }
    }

    /// <summary>Records a path renamed over another, which is how an editor saves.</summary>
    internal void SawRename(string fullPath, string oldFullPath)
    {
        var aFolderMoved = Directory.Exists(fullPath);

        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            OpenOrExtendTheBurst();

            // The temporary file an editor writes and then renames away appeared inside this same burst, so
            // dropping it leaves only the file that was saved. A rename of a path the burst had not seen
            // moves a file that was in the pack, and the path it left changed as much as the path it took.
            var left = _sweep.Named(oldFullPath);
            if (!_changedFiles.Remove(left))
            {
                _changedFiles.Add(left);
            }

            if (aFolderMoved)
            {
                // Every file under it is at a new path, and the rename says nothing about which.
                _wholePack = true;
            }
            else
            {
                _changedFiles.Add(_sweep.Named(fullPath));
            }
        }
    }

    /// <summary>
    /// Records that the watcher stopped being able to say what changed: its buffer overflowed, or it cannot
    /// carry on. Windows then "will only provide blanket notification" (FileSystemWatcher documentation), so
    /// the edit names no file and the watcher is started again the next time the host asks for an edit.
    /// </summary>
    internal void LostTrack()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            OpenOrExtendTheBurst();
            _wholePack = true;
            _restartNeeded = true;
        }
    }

    private FileSystemWatcher StartWatching()
    {
        // The pack's root with everything under it, not the files themselves: an editor saves by writing a
        // sibling temporary file and renaming it over the original, which destroys a watch on the file
        // (fsnotify's README). No NotifyFilter is set, as dotnet-watch's own watcher sets none: catching an
        // event twice costs a coalesced edit, missing one costs a save.
        var watcher = new FileSystemWatcher(_root) { IncludeSubdirectories = true };
        watcher.Created += OnChanged;
        watcher.Changed += OnChanged;
        watcher.Deleted += OnChanged;
        watcher.Renamed += OnRenamed;
        watcher.Error += OnLostTrack;
        watcher.EnableRaisingEvents = true;
        return watcher;
    }

    private void OnChanged(object sender, FileSystemEventArgs e) => SawChange(e.FullPath);

    private void OnRenamed(object sender, RenamedEventArgs e) => SawRename(e.FullPath, e.OldFullPath);

    private void OnLostTrack(object sender, ErrorEventArgs e) => LostTrack();

    /// <summary>
    /// Starts the open burst's quiet window again, settling a burst that already outlived it. Two bursts
    /// further apart than the window therefore stay two edits however rarely the host asks for one. This runs
    /// on the file system's thread, which reads no files, so the burst it closes names what its events named,
    /// whatever else changed goes into the next edit, and what it did name is noted for the next sweep to make
    /// its baseline.
    /// </summary>
    private void OpenOrExtendTheBurst()
    {
        var now = _time.GetTimestamp();
        if (_burstIsOpen && _time.GetElapsedTime(_lastEventAt, now) > QuietWindow)
        {
            _wholePackCoveredWithoutASweep |= _wholePack;
            _coveredWithoutASweep.UnionWith(_changedFiles);
            SettleTheBurst(_wholePack ? ImmutableArray<string>.Empty : [.. _changedFiles]);
        }

        _burstIsOpen = true;
        _lastEventAt = now;
    }

    /// <summary>
    /// Settles the open burst into an edit, unless somebody still has one of its files open for writing: an
    /// editor that is still writing is still saving, so the burst stays open and the rest of the save joins
    /// this edit instead of making a second one. The sizes and write times of the pack's files are compared
    /// as the burst ends, so a change no event reported is in the edit too.
    /// </summary>
    private void TrySettleTheBurst()
    {
        _sweep.Take();
        MakeWhatWentOutWithoutASweepTheBaseline();
        var changed = _sweep.Besides(_wholePack ? [] : [.. _changedFiles]);
        if (_sweep.SomebodyIsStillWritingOneOf(changed) && !TheWaitForAWriterIsOver())
        {
            // The quiet window starts again, so the writer's own next events extend this burst.
            _lastEventAt = _time.GetTimestamp();
            return;
        }

        _sweep.Remember();

        // A burst that named no file still names none: the whole pack has to be read again whatever the
        // stamps say, because what the file system lost is which files it was.
        SettleTheBurst(_wholePack ? ImmutableArray<string>.Empty : changed);
    }

    /// <summary>
    /// Makes this sweep the baseline for whatever an edit that settled on the file system's thread already
    /// named, so the next edit does not name it again. A blanket edit covered every file, and the host reads
    /// the whole pack again when it takes that edit, which it has not taken yet: this sweep is what those
    /// files were when it does.
    /// </summary>
    /// <remarks>
    /// A change to one of these files that the file system never reported, and that landed between the edit
    /// going out and this sweep, goes unnoticed: the sweep is the only thing that would have found it, and it
    /// is what becomes the baseline. Reading the files' sizes and times where that edit settled would catch it,
    /// at the cost of file system work on the watcher's own thread, which "should be as short as possible"
    /// (FileSystemWatcher documentation) because events raised while it runs can overflow its buffer.
    /// </remarks>
    private void MakeWhatWentOutWithoutASweepTheBaseline()
    {
        if (_wholePackCoveredWithoutASweep)
        {
            _wholePackCoveredWithoutASweep = false;
            _sweep.Remember();
        }

        _sweep.Remember(_coveredWithoutASweep);
        _coveredWithoutASweep.Clear();
    }

    /// <summary>
    /// Whether this burst has waited out <see cref="WaitForAWriterAtMost"/>. The wait starts the first time
    /// the burst is held back, so a save that finishes inside it costs the host nothing but one more poll.
    /// </summary>
    private bool TheWaitForAWriterIsOver()
    {
        if (!_waitingForAWriter)
        {
            _waitingForAWriter = true;
            _waitingSince = _time.GetTimestamp();
            return false;
        }

        return _time.GetElapsedTime(_waitingSince) > WaitForAWriterAtMost;
    }

    private void SettleTheBurst(ImmutableArray<string> files)
    {
        // Whatever ends the burst ends its wait for a writer, so the next burst starts its own.
        _waitingForAWriter = false;
        _settled.Enqueue(new PackEdit(_pack, files));
        _changedFiles.Clear();
        _wholePack = false;
        _burstIsOpen = false;
    }
}
