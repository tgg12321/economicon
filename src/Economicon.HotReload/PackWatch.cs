// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.HotReload;

/// <summary>
/// Watches one content pack's folder and reports an editor's save as a single edit. A host polls
/// <see cref="TryTakeEdit"/> on its own thread; nothing of the host's runs on the file system's thread.
/// </summary>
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

    private readonly Lock _gate = new();

    /// <summary>The files of the burst that is open, ordinal so an edit always names them in one order.</summary>
    private readonly SortedSet<string> _changedFiles = new(StringComparer.Ordinal);

    private readonly Queue<PackEdit> _settled = new();
    private readonly string _pack;
    private readonly string _root;
    private readonly TimeProvider _time;

    private FileSystemWatcher _watcher;
    private bool _burstIsOpen;
    private bool _wholePack;
    private bool _restartNeeded;
    private long _lastEventAt;
    private volatile bool _disposed;

    private PackWatch(string pack, string root, TimeProvider time)
    {
        _pack = pack;
        _root = root;
        _time = time;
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
                SettleTheBurst();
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
            _changedFiles.Add(PackRelative(fullPath));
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
            var left = PackRelative(oldFullPath);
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
                _changedFiles.Add(PackRelative(fullPath));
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
    /// further apart than the window therefore stay two edits however rarely the host asks for one.
    /// </summary>
    private void OpenOrExtendTheBurst()
    {
        var now = _time.GetTimestamp();
        if (_burstIsOpen && _time.GetElapsedTime(_lastEventAt, now) > QuietWindow)
        {
            SettleTheBurst();
        }

        _burstIsOpen = true;
        _lastEventAt = now;
    }

    private void SettleTheBurst()
    {
        _settled.Enqueue(new PackEdit(_pack, _wholePack ? [] : [.. _changedFiles]));
        _changedFiles.Clear();
        _wholePack = false;
        _burstIsOpen = false;
    }

    private string PackRelative(string fullPath) =>
        Path.GetRelativePath(_root, fullPath).Replace(Path.DirectorySeparatorChar, '/');
}
