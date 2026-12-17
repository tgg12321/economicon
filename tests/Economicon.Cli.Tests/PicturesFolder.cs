// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// A new folder under the machine's temporary folder for the pictures a test's <c>econ bench --pictures</c>
/// writes, removed on dispose, and only if it holds nothing but pictures: a recursive delete cannot be
/// undone. <see cref="BaselinesFolder"/> is the same for baseline files.
/// </summary>
internal sealed class PicturesFolder : IDisposable
{
    private const string PictureExtension = ".png";

    private PicturesFolder(string path) => Path = path;

    /// <summary>The folder itself, which exists until this is disposed.</summary>
    public string Path { get; }

    public static PicturesFolder Create()
    {
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), $"economicon-picture-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new PicturesFolder(path);
    }

    /// <summary>
    /// The path of this name under the folder, whether anything is there yet or not: a picture a run wrote,
    /// or a folder a run has to make itself.
    /// </summary>
    public string Under(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        var strangers = Directory.GetFileSystemEntries(Path, "*", SearchOption.AllDirectories)
            .Where(entry => !IsPicture(entry))
            .ToArray();
        if (strangers.Length > 0)
        {
            throw new InvalidOperationException(
                $"Not deleting '{Path}': it holds more than pictures: {string.Join(", ", strangers)}");
        }

        Directory.Delete(Path, recursive: true);
    }

    // A picture of this folder or of a folder econ made under it: the whole tree below the one path this
    // made, and nothing but .png files in it.
    private static bool IsPicture(string entry) =>
        Directory.Exists(entry)
        || string.Equals(System.IO.Path.GetExtension(entry), PictureExtension, StringComparison.Ordinal);
}
