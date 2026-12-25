// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Runtime.InteropServices;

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

    /// <summary>The files of the edit being finished: its burst's, and any whose stamp changed.</summary>
    private readonly SortedSet<string> _editFiles = new(StringComparer.Ordinal);

    /// <summary>What the pack's files looked like when the last edit went out.</summary>
    private readonly Dictionary<string, FileStamp> _stamps = new(StringComparer.Ordinal);

    /// <summary>What they look like now, swept whenever a settled burst is being finished.</summary>
    private readonly Dictionary<string, FileStamp> _swept = new(StringComparer.Ordinal);

    private readonly Queue<PackEdit> _settled = new();
    private readonly string _pack;
    private readonly string _root;
    private readonly TimeProvider _time;

    private FileSystemWatcher _watcher;
    private bool _burstIsOpen;
    private bool _wholePack;
    private bool _restartNeeded;
    private bool _waitingForAWriter;
    private long _waitingSince;
    private long _lastEventAt;
    private volatile bool _disposed;

    private PackWatch(string pack, string root, TimeProvider time)
    {
        _pack = pack;
        _root = root;
        _time = time;

        // The files already there are this watch's baseline, not its first edit: without it the first save of
        // a run would name every file of the pack.
        SweepTheFolder();
        RememberTheStamps();
        _watcher = StartWatching();
    }

    /// <summary>
    /// What a sweep reads of one file to tell whether it changed: the size and write time a save moves. An
    /// in-place write that changes neither goes unnoticed, the same boundary chokidar's own comparison of
    /// "size, modification time, existence" has (chokidar's README).
    /// </summary>
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct FileStamp(long Length, long WrittenAt);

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

            return TryFinishTheOldestSettledBurst(out edit);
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

    /// <summary>
    /// Finishes the burst that settled longest ago: the sizes and write times of the pack's files are
    /// compared, so a change no event reported is in the edit too, and the edit waits while somebody still
    /// holds one of its files open for writing, so a reload never reads half a save. Allocates nothing when
    /// no burst has settled, which is almost every tick.
    /// </summary>
    private bool TryFinishTheOldestSettledBurst(out PackEdit edit)
    {
        edit = default;
        if (!_settled.TryPeek(out var burst))
        {
            return false;
        }

        SweepTheFolder();
        var files = burst.Files.IsEmpty ? ImmutableArray<string>.Empty : TheBurstsFilesAndWhatElseChanged(burst);
        if (SomebodyIsStillWritingAFileTheReloadWouldRead(files) && !TheWaitForAWriterIsOver())
        {
            return false;
        }

        _ = _settled.Dequeue();
        _waitingForAWriter = false;
        RememberTheStamps();
        edit = burst with { Files = files };
        return true;
    }

    /// <summary>
    /// The burst's own files together with every file whose stamp moved since the last edit, and every one
    /// that is gone: a file system can lose an event or stop saying what changed, so what the events named is
    /// only part of the answer (work/m5-mod-dev-mode/goal.md, Risks and unknowns).
    /// </summary>
    private ImmutableArray<string> TheBurstsFilesAndWhatElseChanged(PackEdit burst)
    {
        _editFiles.Clear();
        _editFiles.UnionWith(burst.Files);

        foreach (var (file, stamp) in _swept)
        {
            if (!_stamps.TryGetValue(file, out var before) || before != stamp)
            {
                _editFiles.Add(file);
            }
        }

        foreach (var (file, _) in _stamps)
        {
            if (!_swept.ContainsKey(file))
            {
                _editFiles.Add(file);
            }
        }

        return [.. _editFiles];
    }

    /// <summary>
    /// Whether any file the reload would read is still being written. An edit naming no file has the whole
    /// pack read again, so then every file of it has to be finished.
    /// </summary>
    private bool SomebodyIsStillWritingAFileTheReloadWouldRead(ImmutableArray<string> files)
    {
        foreach (var (file, _) in _swept)
        {
            if ((files.IsEmpty || files.Contains(file, StringComparer.Ordinal)) && SomebodyIsStillWriting(Path.Combine(_root, file)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether another handle has <paramref name="path"/> open for writing, which is what a save that has not
    /// finished looks like: a holder that lets a reader in while keeping write access is still writing. A
    /// holder that lets nobody in at all is not necessarily writing, and waiting on it would never end, so
    /// that file goes out in the edit and the read reports what it could not read.
    /// </summary>
    private static bool SomebodyIsStillWriting(string path) =>
        CanBeRead(path, FileShare.ReadWrite) && !CanBeRead(path, FileShare.Read);

    /// <summary>
    /// Whether the file opens for reading while <paramref name="alongside"/> is allowed of everybody else. A
    /// file that is not there at all answers no, which is a deletion the edit already names.
    /// </summary>
    private static bool CanBeRead(string path, FileShare alongside)
    {
        try
        {
            using var probe = new FileStream(path, FileMode.Open, FileAccess.Read, alongside);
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
    /// Whether this edit has waited out <see cref="WaitForAWriterAtMost"/>. The wait starts the first time an
    /// edit is held, so a save that finishes inside it costs the host nothing but one more poll.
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

    private void SweepTheFolder()
    {
        _swept.Clear();

        // The pack folder itself is gone: every file it had counts as changed, and the read says so.
        if (!Directory.Exists(_root))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
        {
            var about = new FileInfo(file);
            _swept[PackRelative(file)] = new FileStamp(about.Length, about.LastWriteTimeUtc.Ticks);
        }
    }

    private void RememberTheStamps()
    {
        _stamps.Clear();
        foreach (var (file, stamp) in _swept)
        {
            _stamps[file] = stamp;
        }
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
