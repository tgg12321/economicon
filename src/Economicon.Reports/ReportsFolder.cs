// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Reports;

/// <summary>
/// Where crash reports go when a game does not name a folder of its own: the place each system keeps the kind
/// of file that outlives the program that wrote it, under a folder named for the game.
/// </summary>
public static class ReportsFolder
{
    /// <summary>The folder a game's reports sit in, so saves and logs can sit beside them later.</summary>
    internal const string Name = "crash-reports";

    // The XDG base directory specification's default when $XDG_STATE_HOME names nothing
    // (https://specifications.freedesktop.org/basedir-spec/latest/).
    private const string StateHomeUnderHome = ".local";
    private const string StateHomeFolder = "state";

    /// <summary>
    /// The folder <paramref name="game"/>'s crash reports go in on this system. The engine's own programs
    /// pass the engine's name; a game passes its own, so two games on one PC never mix their reports.
    /// </summary>
    public static string Default(string game)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(game);
        return Path.Combine(WhereThisSystemKeepsDiagnostics(), game, Name);
    }

    /// <summary>
    /// The XDG state folder: what <paramref name="xdgStateHome"/> names when it names a full path, and
    /// otherwise the specification's default under <paramref name="home"/>. The specification says a relative
    /// path in one of its variables "should consider the path invalid and ignore it".
    /// </summary>
    internal static string StateHomeOf(string? xdgStateHome, string home) =>
        !string.IsNullOrEmpty(xdgStateHome) && Path.IsPathRooted(xdgStateHome)
            ? xdgStateHome
            : Path.Combine(home, StateHomeUnderHome, StateHomeFolder);

    // Windows: the non-roaming per-user folder, because a crash report is about this machine and must not
    // follow the user to another. macOS: ~/Library/Logs, which Apple documents as holding "log files for the
    // console and specific system services" and which the Console app shows. Elsewhere: the XDG state
    // folder, whose specification gives "actions history (logs, history, recently used files, ...)" as what
    // state is for - not the cache folder, which a cleaner may empty, and not the data folder, which is for
    // what the user would miss.
    private static string WhereThisSystemKeepsDiagnostics()
    {
        if (OperatingSystem.IsWindows())
        {
            return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return OperatingSystem.IsMacOS()
            ? Path.Combine(home, "Library", "Logs")
            : StateHomeOf(Environment.GetEnvironmentVariable("XDG_STATE_HOME"), home);
    }
}
