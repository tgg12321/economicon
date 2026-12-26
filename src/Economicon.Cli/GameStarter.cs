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
        new("check.yml.template", ".github/workflows/check.yml"),
        new("gitignore.template", ".gitignore"),
        new("CLAUDE.md.template", "CLAUDE.md"),
        new("Directory.Build.props.template", "Directory.Build.props"),
        new("Directory.Build.targets.template", "Directory.Build.targets"),
        new("Directory.Packages.props.template", "Directory.Packages.props"),
        new("Game.slnx.template", "Game.slnx"),
        new("LICENSE-NOTE.md.template", "LICENSE-NOTE.md"),
        new("README.md.template", "README.md"),

        // The one file of the starter that is no template: the engine commit the game pins, read off the
        // engine checkout beside it where there is one (EnginePin).
        new(Template: null, "engine-version.txt"),
        new("check.ps1.template", "scripts/check.ps1"),
        new("Game.Run.csproj.template", "src/Game.Run/Game.Run.csproj"),
        new("GameJson.cs.template", "src/Game.Run/GameJson.cs"),
        new("GameLook.cs.template", "src/Game.Run/GameLook.cs"),
        new("GameReadings.cs.template", "src/Game.Run/GameReadings.cs"),
        new("GameReport.cs.template", "src/Game.Run/GameReport.cs"),
        new("GameRun.cs.template", "src/Game.Run/GameRun.cs"),
        new("GameScreen.cs.template", "src/Game.Run/GameScreen.cs"),
        new("GameScreensJson.cs.template", "src/Game.Run/GameScreensJson.cs"),
        new("GameScreensModule.cs.template", "src/Game.Run/GameScreensModule.cs"),
        new("GameWorld.cs.template", "src/Game.Run/GameWorld.cs"),
        new("Program.cs.template", "src/Game.Run/Program.cs"),
        new("ScreenLoading.cs.template", "src/Game.Run/ScreenLoading.cs"),
        new("ScreenShown.cs.template", "src/Game.Run/ScreenShown.cs"),
        new("ThingHeld.cs.template", "src/Game.Run/ThingHeld.cs"),
        new("ThingRow.cs.template", "src/Game.Run/ThingRow.cs"),
        new("Game.csproj.template", "src/Game/Game.csproj"),
        new("GameDefs.cs.template", "src/Game/GameDefs.cs"),
        new("GameModule.cs.template", "src/Game/GameModule.cs"),
        new("GamePack.cs.template", "src/Game/GamePack.cs"),
        new("ThingDef.cs.template", "src/Game/ThingDef.cs"),
        new("look.json.template", "src/Game/pack/defs/look.json"),
        new("screens.json.template", "src/Game/pack/defs/screens.json"),
        new("things.json.template", "src/Game/pack/defs/things.json"),
        new("words.json.template", "src/Game/pack/defs/words.json"),
        new("pack.json.template", "src/Game/pack/pack.json"),
        new("tests.Directory.Build.props.template", "tests/Directory.Build.props"),
        new("GainingSystemTests.cs.template", "tests/Game.Tests/GainingSystemTests.cs"),
        new("Game.Tests.csproj.template", "tests/Game.Tests/Game.Tests.csproj"),
        new("GameUnderTest.cs.template", "tests/Game.Tests/GameUnderTest.cs"),
        new("ScreenTests.cs.template", "tests/Game.Tests/ScreenTests.cs"),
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
        // Asked once, before anything is written: every file is written from one reading of the engine
        // beside the game, and a game whose pin could not be read is written all the same (EnginePin).
        var pin = EnginePin.OfTheEngineBeside(folder);
        Directory.CreateDirectory(folder);
        foreach (var file in Files)
        {
            var path = Path.Combine(folder, file.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, file.Text(pin));
        }

        return [.. Files.Select(static file => file.Path)];
    }
}
