// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// A new folder under the repo's git-ignored <c>tmp/</c>, removed on dispose. A project written here is built
/// with the repo's own Directory.Build.props, package versions and global.json, and is in no solution.
/// </summary>
internal sealed class ScratchFolder : IDisposable
{
    private readonly string _path;

    private ScratchFolder(string path) => _path = path;

    public static ScratchFolder Create()
    {
        var path = Path.Combine(FindRepoRoot(), "tmp", "quality-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return new ScratchFolder(path);
    }

    public string PathOf(string fileName) => Path.Combine(_path, fileName);

    public string Write(string fileName, string content)
    {
        var file = PathOf(fileName);
        File.WriteAllText(file, content);
        return file;
    }

    public void Dispose() => Directory.Delete(_path, recursive: true);

    private static string FindRepoRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Economicon.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException($"No Economicon.slnx above {AppContext.BaseDirectory}.");
    }
}
