// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace Economicon.HotReload;

/// <summary>
/// What the files of one pack folder looked like when the last edit went out, and what they look like now.
/// A file system can lose an event or stop saying what changed, so a watch compares sizes and write times
/// whenever a burst ends, and asks whether a file somebody still holds open for writing is a save that has
/// not finished (work/m5-mod-dev-mode/goal.md, Risks and unknowns).
/// </summary>
internal sealed class PackSweep
{
    private readonly SortedSet<string> _changed = new(StringComparer.Ordinal);

    /// <summary>What the files looked like when the last edit went out.</summary>
    private readonly Dictionary<string, FileStamp> _remembered = new(StringComparer.Ordinal);

    /// <summary>What the last <see cref="Take"/> found.</summary>
    private readonly Dictionary<string, FileStamp> _swept = new(StringComparer.Ordinal);

    private readonly string _root;

    internal PackSweep(string root)
    {
        _root = root;

        // The files already there are the baseline, not the first edit: without this the first save of a run
        // would name every file of the pack.
        Take();
        Remember();
    }

    /// <summary>
    /// What a sweep reads of one file to tell whether it changed: the size and write time a save moves. An
    /// in-place write that changes neither goes unnoticed, the same boundary chokidar's own comparison of
    /// "size, modification time, existence" has (chokidar's README).
    /// </summary>
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct FileStamp(long Length, long WrittenAt);

    /// <summary>What a file under this pack's root is called in an edit: '/' on every platform.</summary>
    internal string Named(string fullPath) =>
        Path.GetRelativePath(_root, fullPath).Replace(Path.DirectorySeparatorChar, '/');

    /// <summary>Reads the folder again, so <see cref="Besides"/> can say what moved since the last edit.</summary>
    internal void Take()
    {
        _swept.Clear();

        // The pack folder itself is gone: every file it had counts as changed, and the read says so.
        if (!Directory.Exists(_root))
        {
            return;
        }

        // Through a DirectoryInfo, not Directory.EnumerateFiles: the enumeration fills each FileInfo's size
        // and times as it walks the folder, so reading them asks the file system nothing more.
        foreach (var about in new DirectoryInfo(_root).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            _swept[Named(about.FullName)] = new FileStamp(about.Length, about.LastWriteTimeUtc.Ticks);
        }
    }

    /// <summary>
    /// <paramref name="files"/> together with every file whose stamp moved since the last edit and every one
    /// that is gone, in one ordinal order.
    /// </summary>
    internal ImmutableArray<string> Besides(ImmutableArray<string> files)
    {
        _changed.Clear();
        _changed.UnionWith(files);

        foreach (var (file, stamp) in _swept)
        {
            if (!_remembered.TryGetValue(file, out var before) || before != stamp)
            {
                _changed.Add(file);
            }
        }

        foreach (var (file, _) in _remembered)
        {
            if (!_swept.ContainsKey(file))
            {
                _changed.Add(file);
            }
        }

        return [.. _changed];
    }

    /// <summary>
    /// Whether any of <paramref name="files"/> is still being written. Only the files that changed are ever
    /// asked: one nobody touched cannot be half-saved, which is what keeps a settled edit's cost the sweep
    /// plus a handful of opens rather than an open per file of the pack.
    /// </summary>
    internal bool SomebodyIsStillWritingOneOf(ImmutableArray<string> files)
    {
        foreach (var file in files)
        {
            // Not the ones that are gone: there is nothing left to wait for, and the read says they are gone.
            if (_swept.ContainsKey(file) && SomebodyIsStillWriting(Path.Combine(_root, file)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Keeps the last sweep as the baseline the next one is measured against.</summary>
    internal void Remember()
    {
        _remembered.Clear();
        foreach (var (file, stamp) in _swept)
        {
            _remembered[file] = stamp;
        }
    }

    /// <summary>
    /// Keeps only <paramref name="files"/> of the last sweep as their own baseline, for an edit that went out
    /// naming them where no sweep runs: without this the next sweep finds them changed and the edit it settles
    /// names them a second time. A file the edit named because it was gone is dropped from the baseline, so
    /// the next edit does not name it as gone again.
    /// </summary>
    internal void Remember(IEnumerable<string> files)
    {
        foreach (var file in files)
        {
            if (_swept.TryGetValue(file, out var stamp))
            {
                _remembered[file] = stamp;
            }
            else
            {
                _remembered.Remove(file);
            }
        }
    }

    /// <summary>
    /// Whether this system's share mode can tell a file somebody still holds open for writing from any other
    /// file. Windows refuses to open a file for reading while denying a writer alongside, which is the second
    /// of the two asks in <see cref="SomebodyIsStillWriting"/>. .NET on Unix answers both asks with the one
    /// advisory lock -- "This is only advisory locking. FileShare.None implies an exclusive lock on the file
    /// and all other modes use a shared lock" (dotnet/runtime,
    /// src/libraries/System.Private.CoreLib/src/Microsoft/Win32/SafeHandles/SafeFileHandle.Unix.cs) -- so
    /// there both asks take the same shared lock, no pair of opens tells a writer from a reader, and nor does
    /// anything else a watch can ask: an editor takes no lock at all. On those systems the quiet window, and
    /// the reload's own read and validation of the whole file, are what keep half a save out of use
    /// (work/m5-mod-dev-mode/questions.md, A10).
    /// </summary>
    internal static bool TheShareModeTellsAWriterApart => OperatingSystem.IsWindows();

    /// <summary>
    /// Whether another handle has <paramref name="path"/> open for writing, which is what a save that has not
    /// finished looks like: a holder that lets a reader in while keeping write access is still writing. A
    /// holder that lets nobody in at all is not necessarily writing, and waiting on it would never end, so
    /// that file goes out in the edit and the read reports what it could not read. Where the share mode
    /// answers no such question, nothing is waited for and neither open is made at all.
    /// </summary>
    private static bool SomebodyIsStillWriting(string path) =>
        TheShareModeTellsAWriterApart
        && CanBeRead(path, FileShare.ReadWrite)
        && !CanBeRead(path, FileShare.Read);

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
}
