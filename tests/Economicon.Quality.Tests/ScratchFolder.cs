// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// A new folder under the repo's git-ignored <c>tmp/</c>, removed on dispose. A project written here is built
/// with the repo's own Directory.Build.props, package versions and global.json, and is in no solution.
/// </summary>
internal sealed class ScratchFolder : IDisposable
{
    // Windows removes a directory only once the last handle to it is closed ("RemoveDirectory marks a
    // directory for deletion on close"), so a process that has been seen to exit can still hold the folder
    // it was working in for a moment longer - which took CI's Windows gate down on a two-markdown-file
    // commit (work/build-modes/progress.md, T1 and T9). Waiting the folder out costs nothing when it is free
    // on the first try, which is every measured run on the owner's PC.
    private static readonly TimeSpan WhileAFolderIsLetGoOf = TimeSpan.FromSeconds(1);

    private ScratchFolder(string root) => Root = root;

    public string Root { get; }

    public static ScratchFolder Create()
    {
        var path = Path.Combine(Worktree.Root, "tmp", "quality-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return new ScratchFolder(path);
    }

    public string PathOf(string fileName) => Path.Combine(Root, fileName);

    public string Write(string fileName, string content)
    {
        var file = PathOf(fileName);
        File.WriteAllText(file, content);
        return file;
    }

    public void Dispose()
    {
        if (SpinWait.SpinUntil(DeletedUnlessHeld, WhileAFolderIsLetGoOf))
        {
            return;
        }

        // The window is over, so nothing was swallowed: this attempt is the one whose exception the caller
        // sees, and a folder held for good still fails.
        Directory.Delete(Root, recursive: true);
    }

    private bool DeletedUnlessHeld()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
            return true;
        }
        // Not DirectoryNotFoundException, which is an IOException too: a folder that is already gone is not
        // a folder being let go of, and waiting a second for it would hide the real mistake.
        catch (IOException stillHeld) when (stillHeld is not DirectoryNotFoundException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
