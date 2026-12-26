// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Quality.Tests;

/// <summary>
/// A second path to a folder that reaches it through a link, so a test can give code a path spelled the way
/// macOS spells every temp path: <c>Path.GetTempPath()</c> there answers <c>$TMPDIR</c> under <c>/var</c>,
/// which is a link to <c>private/var</c> (work/bench-ab/progress.md, T14).
/// </summary>
internal static class LinkedFolder
{
    private static readonly TimeSpan LinkTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    /// <summary>
    /// Makes a link beside <paramref name="folder"/> that leads to it, and answers the link's path. Delete it
    /// with <see cref="Delete"/>: deleting the folder leaves the link behind.
    /// </summary>
    public static Task<string> ToAsync(string folder) => AtAsync(folder + "-through-a-link", folder);

    /// <summary>
    /// Makes the link at <paramref name="link"/> instead of beside the folder, for a test that needs it under
    /// a name of its own: a game created by <c>econ new-game</c> finds the engine by walking up for a folder
    /// named <c>economicon</c>, so only a link of that name puts a copy of the engine where the game looks
    /// (<see cref="NewGameBuildsTests"/>).
    /// </summary>
    public static async Task<string> AtAsync(string link, string folder)
    {
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, folder);
            return link;
        }

        // A Windows symbolic link needs a privilege this machine does not hand out, and a junction needs
        // none; both are reparse points and a path through either resolves the same way. .NET has no junction
        // API, so this is mklink's one job.
        var made = await Command.RunAsync(
            Path.GetDirectoryName(link)!, LinkTimeout, "cmd", "/c", "mklink", "/J", link, folder);
        return made.ExitCode == 0 && Directory.Exists(link)
            ? link
            : throw new InvalidOperationException($"No junction at '{link}' leading to '{folder}': {made.Output}");
    }

    /// <summary>Removes the link and not what it leads to.</summary>
    public static void Delete(string? link)
    {
        if (link is not null && Directory.Exists(link))
        {
            // Delete, not FolderRemoval.Delete: a link is one entry, and deleting it recursively would take
            // the folder it leads to with it.
            Directory.Delete(link);
        }
    }
}
