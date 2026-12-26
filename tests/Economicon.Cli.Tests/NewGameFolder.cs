// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli.Tests;

/// <summary>
/// A folder of its own under the machine's temporary folder for a test of <c>econ new-game</c>, with the
/// folder the verb is told to write into one level inside it, so a test can see whether anything was written
/// outside the folder it asked for. Removed on dispose.
/// </summary>
internal sealed class NewGameFolder : IDisposable
{
    private NewGameFolder(string root) => Root = root;

    /// <summary>The folder the game's folder sits in, which the verb is never told about.</summary>
    public string Root { get; }

    /// <summary>Where the verb is told to write. Not made yet: the verb makes it.</summary>
    public string Game => Path.Combine(Root, "my-game");

    public static NewGameFolder Create()
    {
        var root = Path.Combine(Path.GetTempPath(), $"economicon-new-game-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        return new NewGameFolder(root);
    }

    /// <summary>A path inside the holding folder, which the verb may be told to write into instead.</summary>
    public string PathOf(string name) => Path.Combine(Root, name);

    /// <summary>Everything under the holding folder, as paths from it with forward slashes.</summary>
    public string[] Everything() =>
        [.. Directory.GetFileSystemEntries(Root, "*", SearchOption.AllDirectories)
            .Select(entry => Path.GetRelativePath(Root, entry).Replace(Path.DirectorySeparatorChar, '/'))
            .Order(StringComparer.Ordinal)];

    /// <summary>The files the verb wrote, as paths from the game's folder with forward slashes.</summary>
    public string[] Files() =>
        Directory.Exists(Game)
            ? [.. Directory.GetFiles(Game, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(Game, file).Replace(Path.DirectorySeparatorChar, '/'))
                .Order(StringComparer.Ordinal)]
            : [];

    public string Text(string file) => File.ReadAllText(Path.Combine(Game, file));

    // Root is only ever the absolute path Create made under a name of its own under the temporary folder, so
    // this deletes nothing a test did not make.
    public void Dispose() => Directory.Delete(Root, recursive: true);
}
