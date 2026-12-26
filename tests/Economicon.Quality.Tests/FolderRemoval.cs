// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// Removes a folder a test made, waiting out whatever still holds it. Windows removes a directory only once
/// the last handle to it is closed ("RemoveDirectory marks a directory for deletion on close"), so a process
/// that has been seen to exit can hold the folder it was working in for a moment longer - which took CI's
/// Windows gate down on a two-markdown-file commit (work/build-modes/progress.md, T1 and T9).
/// </summary>
internal static class FolderRemoval
{
    // Twice the longest wait MSBuild's own directory delete allows, and hundreds of times the longest release
    // measured on the owner's PC. Waiting costs nothing when the folder is free on the first try, which is
    // every measured run there, and a folder held for good still fails - a second later.
    private static readonly TimeSpan WhileAFolderIsLetGoOf = TimeSpan.FromSeconds(1);

    public static void Delete(string folder)
    {
        if (SpinWait.SpinUntil(() => DeletedUnlessHeld(folder), WhileAFolderIsLetGoOf))
        {
            return;
        }

        // A read-only file is no transient hold: git writes the objects of a checkout read-only, and Windows
        // will not delete one however long it is waited on. The attribute is cleared only once the waiting is
        // over, so a folder that was free on the first try is never walked.
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        // The window is over, so nothing was swallowed: this attempt is the one whose exception the caller
        // sees, and a folder held for good still fails.
        Directory.Delete(folder, recursive: true);
    }

    private static bool DeletedUnlessHeld(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
            return true;
        }
        // Not DirectoryNotFoundException, which is an IOException too: a folder that is already gone is not a
        // folder being let go of, and waiting a second for it would hide the real mistake.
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
