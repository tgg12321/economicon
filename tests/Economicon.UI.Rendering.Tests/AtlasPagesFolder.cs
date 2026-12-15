// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Rendering.Tests;

/// <summary>
/// A new folder under the machine's temporary folder for the atlas pictures a test writes, removed on
/// dispose, and only if it holds nothing but page pictures, in it or in folders under it (econ bench gives
/// each scenario a folder of its own): a recursive delete cannot be undone.
/// </summary>
internal sealed class AtlasPagesFolder : IDisposable
{
    private AtlasPagesFolder(string path) => Path = path;

    public string Path { get; }

    public static AtlasPagesFolder Create()
    {
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), $"economicon-atlas-pages-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new AtlasPagesFolder(path);
    }

    public void Dispose()
    {
        var strangers = Directory.GetFileSystemEntries(Path, "*", SearchOption.AllDirectories)
            .Where(entry => !IsAPagePicture(entry) && !Directory.Exists(entry))
            .ToArray();
        if (strangers.Length > 0)
        {
            throw new InvalidOperationException(
                $"Not deleting '{Path}': it holds more than page pictures: {string.Join(", ", strangers)}");
        }

        Directory.Delete(Path, recursive: true);
    }

    private static bool IsAPagePicture(string entry) =>
        File.Exists(entry)
        && System.IO.Path.GetFileName(entry).StartsWith("atlas-page-", StringComparison.Ordinal)
        && string.Equals(System.IO.Path.GetExtension(entry), ".png", StringComparison.Ordinal);
}
