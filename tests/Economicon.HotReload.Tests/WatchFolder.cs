// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Economicon.HotReload.Tests;

/// <summary>
/// A new folder under the machine's temporary folder standing in for a content pack a watcher is over,
/// removed on dispose. A real folder, because the watcher asks the file system whether a path it was told
/// about is a folder, and because the end-to-end tests put a real save through a real watcher.
/// </summary>
internal sealed class WatchFolder : IDisposable
{
    private const string Prefix = "economicon-hot-reload-tests-";

    private WatchFolder(string path) => Path = path;

    public string Path { get; }

    public static WatchFolder Create()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{Prefix}{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new WatchFolder(path);
    }

    /// <summary>The full path of a file or folder in this folder, as the watcher would be told it.</summary>
    public string PathOf(string relativePath) =>
        System.IO.Path.Combine(Path, relativePath.Replace('/', System.IO.Path.DirectorySeparatorChar));

    /// <summary>Writes one file, making the folders above it.</summary>
    public void Write(string relativePath, string text)
    {
        var full = PathOf(relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, Encoding.UTF8.GetBytes(text));
    }

    /// <summary>Copies a folder's whole tree into this folder, so a test can edit a pack of its own.</summary>
    public void CopyFrom(string relativePath, string sourceFolder)
    {
        var target = PathOf(relativePath);
        foreach (var source in Directory.EnumerateFiles(sourceFolder, "*", SearchOption.AllDirectories))
        {
            var copy = System.IO.Path.Combine(target, System.IO.Path.GetRelativePath(sourceFolder, source));
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(copy)!);
            File.Copy(source, copy);
        }
    }

    /// <summary>Makes a folder inside this folder, so the watcher sees a path that is one.</summary>
    public void WriteFolder(string relativePath) => Directory.CreateDirectory(PathOf(relativePath));

    /// <summary>
    /// Saves a file the way an editor does: writes a sibling temporary file and renames it over the original.
    /// </summary>
    public void SaveAtomically(string relativePath, string text)
    {
        var full = PathOf(relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        var temporary = full + ".tmp";
        File.WriteAllBytes(temporary, Encoding.UTF8.GetBytes(text));
        File.Move(temporary, full, overwrite: true);
    }

    public void Dispose()
    {
        // A recursive delete cannot be undone, so it runs only on a path this folder made: under the
        // machine's temporary folder, named with this class's own prefix.
        var expected = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Prefix);
        if (!Path.StartsWith(expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Not deleting '{Path}': it is not a folder this test made.");
        }

        Directory.Delete(Path, recursive: true);
    }
}
