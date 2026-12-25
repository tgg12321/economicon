// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// The folder one player's own files for one game live in: their settings, and later whatever else belongs to
/// the person and not to the installation. <see cref="ForGame"/> answers the system's own per-user place; a
/// caller that must not touch it - every test, and a game run from a folder of its own - is handed one by
/// <see cref="At"/> instead, so nothing can reach the real folder by accident
/// (work/window-settings/goal.md, *Decisions already made*).
/// </summary>
public sealed class PlayerFolder
{
    private PlayerFolder(string path) => Path = path;

    /// <summary>The folder's absolute path. Asking for it creates nothing: only a write does.</summary>
    public string Path { get; }

    /// <summary>
    /// Where this system keeps <paramref name="game"/>'s files for the user running it: the roaming
    /// application-data folder on Windows, the application-support folder on macOS and the XDG config home on
    /// Linux, each under the game's own name. Never the folder the program runs from, which an installed
    /// game may not write to.
    /// </summary>
    /// <param name="game">
    /// The game's folder name, a plain name and not a path: a player sees it, so the game chooses it.
    /// </param>
    /// <exception cref="ArgumentException">
    /// <paramref name="game"/> is blank, names a path rather than one folder, or holds a character this
    /// system refuses in a name.
    /// </exception>
    public static PlayerFolder ForGame(string game)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(game);
        if (IsNotAPlainName(game))
        {
            throw new ArgumentException(
                $"A game's folder name must be one plain name and not a path, but the game was '{game}'.",
                nameof(game));
        }

        // ApplicationData is the per-user place for settings on all three systems, and the only one of the
        // two application-data folders that honours XDG_CONFIG_HOME on Linux; DoNotVerify keeps the lookup
        // free of the file system, so asking where the folder is never creates or touches anything
        // (dotnet/runtime, Environment.GetFolderPathCore.Unix.cs; work/window-settings/progress.md, T1).
        var perUser = Environment.GetFolderPath(
            Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        return new PlayerFolder(System.IO.Path.Combine(perUser, game));
    }

    /// <summary>
    /// A folder of the caller's own at <paramref name="path"/>, which is never the real one: what a test and
    /// a portable install use.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="path"/> is blank.</exception>
    public static PlayerFolder At(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return new PlayerFolder(path);
    }

    /// <summary>The path of one file in the folder.</summary>
    /// <exception cref="ArgumentException"><paramref name="name"/> is blank.</exception>
    public string File(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return System.IO.Path.Combine(Path, name);
    }

    // A name with a separator in it, a relative step, or a character this system refuses would put the
    // folder somewhere the game did not name. The separators are checked by hand because the invalid-name
    // characters of a Unix system hold only the null character and the forward slash.
    private static bool IsNotAPlainName(string game) =>
        game is "." or ".."
        || game.Contains('/', StringComparison.Ordinal)
        || game.Contains('\\', StringComparison.Ordinal)
        || game.AsSpan().IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0;
}
