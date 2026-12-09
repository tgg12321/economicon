// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// A new folder under the machine's temporary folder for a test's trail file, removed on dispose, and only if
/// it holds nothing but that one file: a recursive delete cannot be undone.
/// </summary>
internal sealed class TrailFolder : IDisposable
{
    private const string TrailFile = "trail.txt";

    private TrailFolder(string path) => Path = path;

    public string Path { get; }

    /// <summary>The path to hand <c>--out</c>.</summary>
    public string Trail => System.IO.Path.Combine(Path, TrailFile);

    public static TrailFolder Create()
    {
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), $"economicon-trail-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);

        return new TrailFolder(path);
    }

    public void Dispose()
    {
        var strangers = Directory.GetFileSystemEntries(Path, "*", SearchOption.AllDirectories)
            .Where(entry => !string.Equals(entry, Trail, StringComparison.Ordinal))
            .ToArray();
        if (strangers.Length > 0)
        {
            throw new InvalidOperationException(
                $"Not deleting '{Path}': it holds more than the trail file: {string.Join(", ", strangers)}");
        }

        Directory.Delete(Path, recursive: true);
    }
}
