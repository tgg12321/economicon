// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;

namespace Economicon.Cli.Tests;

/// <summary>
/// A new folder under the machine's temporary folder standing in for a player's own folder, removed on
/// dispose, and only if it holds nothing but the settings file and the two names a save goes through: a
/// recursive delete cannot be undone, and no test may reach the player's real folder.
/// </summary>
internal sealed class SettingsFolder : IDisposable
{
    private static readonly string[] TheNamesASaveUses =
    [
        SettingsFile.Name,
        SettingsFile.NameWhileItIsWritten,
        SettingsFile.NameWhenItIsKeptAside,
    ];

    private SettingsFolder(string path) => Path = path;

    public string Path { get; }

    public static SettingsFolder Create()
    {
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), $"economicon-settings-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new SettingsFolder(path);
    }

    /// <summary>The path a file of this name has in the folder, whether it has been written yet or not.</summary>
    public string FilePath(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        var strangers = Directory.GetFileSystemEntries(Path, "*", SearchOption.AllDirectories)
            .Where(entry => !IsASettingsFile(entry) && !Directory.Exists(entry))
            .ToArray();
        if (strangers.Length > 0)
        {
            throw new InvalidOperationException(
                $"Not deleting '{Path}': it holds more than a player's settings file: "
                + string.Join(", ", strangers));
        }

        Directory.Delete(Path, recursive: true);
    }

    private bool IsASettingsFile(string entry) =>
        File.Exists(entry)
        && string.Equals(System.IO.Path.GetDirectoryName(entry), Path, StringComparison.Ordinal)
        && TheNamesASaveUses.Contains(System.IO.Path.GetFileName(entry), StringComparer.Ordinal);
}
