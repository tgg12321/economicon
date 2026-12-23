// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// A new folder under the repo's git-ignored <c>tmp/</c>, removed on dispose. A project written here is built
/// with the repo's own Directory.Build.props, package versions and global.json, and is in no solution.
/// </summary>
internal sealed class ScratchFolder : IDisposable
{
    private ScratchFolder(string root) => Root = root;

    public string Root { get; }

    public static ScratchFolder Create()
    {
        var path = Path.Combine(Worktree.Root, "tmp", "quality-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return new ScratchFolder(path);
    }

    /// <summary>
    /// A new folder outside the checkout, removed on dispose. A project written here inherits nothing of the
    /// repository's: no Directory.Build.props, no package versions, no global.json, as a modder's folder
    /// anywhere on their disk inherits nothing.
    /// </summary>
    public static ScratchFolder CreateOutsideTheRepository()
    {
        var path = Path.Combine(
            Path.GetTempPath(), "economicon-quality-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return new ScratchFolder(path);
    }

    /// <summary>The path of a file in this folder; <paramref name="fileName"/> may name a subfolder.</summary>
    public string PathOf(string fileName) => Path.Combine(Root, fileName);

    public string Write(string fileName, string content)
    {
        var file = PathOf(fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
        return file;
    }

    // A build this folder held can still be letting go of it: FolderRemoval waits that out and nothing else.
    public void Dispose() => FolderRemoval.Delete(Root);
}
