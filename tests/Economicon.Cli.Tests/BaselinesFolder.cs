// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// A new folder under the machine's temporary folder for a test's baseline files, removed on dispose, and
/// only if it holds nothing but baseline files and empty folders: a recursive delete cannot be undone.
/// </summary>
internal sealed class BaselinesFolder : IDisposable
{
    private const string BaselineFileExtension = ".jsonl";

    private BaselinesFolder(string path) => Path = path;

    public string Path { get; }

    public static BaselinesFolder Create()
    {
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), $"economicon-baseline-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new BaselinesFolder(path);
    }

    /// <summary>The path a baseline file of this name has, whether it has been written yet or not.</summary>
    public string FilePath(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        var strangers = Directory.GetFileSystemEntries(Path, "*", SearchOption.AllDirectories)
            .Where(entry => !IsBaselineFile(entry) && !Directory.Exists(entry))
            .ToArray();
        if (strangers.Length > 0)
        {
            throw new InvalidOperationException(
                $"Not deleting '{Path}': it holds more than baseline files and empty folders: "
                + string.Join(", ", strangers));
        }

        Directory.Delete(Path, recursive: true);
    }

    private bool IsBaselineFile(string entry) =>
        File.Exists(entry)
        && string.Equals(System.IO.Path.GetDirectoryName(entry), Path, StringComparison.Ordinal)
        && string.Equals(System.IO.Path.GetExtension(entry), BaselineFileExtension, StringComparison.Ordinal);
}
