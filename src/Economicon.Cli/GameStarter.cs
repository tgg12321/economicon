// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Cli;

/// <summary>
/// The game <c>econ new-game</c> writes: every file of the starter and the path it takes in the created
/// folder, in the order the report names them. This list is the one place a file of the starter is declared,
/// so a template added to <c>starter/</c> and not to this list is written nowhere, and a path named here
/// with no template behind it fails loudly when the file is read (<see cref="StarterFile.Text"/>).
/// </summary>
internal static class GameStarter
{
    /// <summary>
    /// The engine's own solution file, which marks an engine checkout. A game sits beside such a checkout
    /// and never inside one: the game's build props walk up for this very file, and a game inside the
    /// checkout would be built by the engine's own solution and gate as well (questions.md, A1).
    /// </summary>
    public const string TheEnginesSolution = "Economicon.slnx";

    /// <summary>Every file of the starter, in ordinal order of the path it takes in the game.</summary>
    public static ImmutableArray<StarterFile> Files { get; } =
    [
        new("Directory.Build.props.template", "Directory.Build.props"),
        new("Directory.Packages.props.template", "Directory.Packages.props"),
        new("Game.slnx.template", "Game.slnx"),
        new("README.md.template", "README.md"),
        new("Game.csproj.template", "src/Game/Game.csproj"),
        new("Program.cs.template", "src/Game/Program.cs"),
    ];

    /// <summary>
    /// The engine checkout <paramref name="folder"/> is inside, or null where it is inside none. The folder
    /// itself counts: a game written straight into a checkout is as much inside it as one written deeper.
    /// </summary>
    public static string? TheEngineCheckoutAround(string folder)
    {
        for (var at = new DirectoryInfo(folder); at is not null; at = at.Parent)
        {
            if (File.Exists(Path.Combine(at.FullName, TheEnginesSolution)))
            {
                return at.FullName;
            }
        }

        return null;
    }

    /// <summary>
    /// Writes the whole starter into <paramref name="folder"/>, making it and the folders its files sit in,
    /// and answers the paths it wrote in the order they are declared. The template's own bytes are written
    /// as they are, so a game created on Windows, Linux and macOS holds the same files to the byte.
    /// </summary>
    public static ImmutableArray<string> WriteInto(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (var file in Files)
        {
            var path = Path.Combine(folder, file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file.Text());
        }

        return [.. Files.Select(static file => file.Path)];
    }
}
