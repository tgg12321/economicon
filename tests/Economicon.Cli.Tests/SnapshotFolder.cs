// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using Economicon.Sim;

namespace Economicon.Cli.Tests;

/// <summary>
/// A new folder under the machine's temporary folder for the snapshot files a test writes, removed on
/// dispose, and only if it holds nothing but those files: a recursive delete cannot be undone.
/// </summary>
internal sealed class SnapshotFolder : IDisposable
{
    private readonly List<string> _written = [];

    private SnapshotFolder(string path) => Path = path;

    public string Path { get; }

    public static SnapshotFolder Create()
    {
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), $"economicon-snapshot-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new SnapshotFolder(path);
    }

    /// <summary>Writes a snapshot of this world in chunks of this size, and answers its path.</summary>
    public string Write(string name, World world, int chunkBytes)
    {
        var path = PathOf(name);
        using (var file = File.Create(path))
        {
            WorldSnapshot.Of(world).WriteTo(file, chunkBytes);
        }

        _written.Add(path);
        return path;
    }

    /// <summary>Writes a file of exactly these bytes, which need not be a snapshot, and answers its path.</summary>
    public string WriteBytes(string name, ReadOnlySpan<byte> bytes)
    {
        var path = PathOf(name);
        File.WriteAllBytes(path, bytes);
        _written.Add(path);
        return path;
    }

    /// <summary>The path a file of this name would have, whether it was written or not.</summary>
    public string PathOf(string name) => System.IO.Path.Combine(Path, name);

    /// <summary>
    /// The path of a file something else is about to write here, a picture a command writes among them, so
    /// that dispose counts it as one of this folder's own and removes it with the rest.
    /// </summary>
    public string PathOfOneToBeWritten(string name)
    {
        var path = PathOf(name);
        _written.Add(path);
        return path;
    }

    public void Dispose()
    {
        var strangers = Directory.GetFileSystemEntries(Path, "*", SearchOption.AllDirectories)
            .Where(entry => !_written.Contains(entry, StringComparer.Ordinal))
            .ToArray();
        if (strangers.Length > 0)
        {
            throw new InvalidOperationException(
                $"Not deleting '{Path}': it holds more than the files written to it: {string.Join(", ", strangers)}");
        }

        Directory.Delete(Path, recursive: true);
    }
}
