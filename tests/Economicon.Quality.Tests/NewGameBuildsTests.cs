// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What <c>econ new-game</c> really leaves behind: a folder that builds in Release against a copy of the
/// engine beside it and ships that engine with the game. The built econ writes the folder as a process, so
/// the starter is read out of the binary a developer would run and not out of this checkout
/// (work/m7-new-game-guide/progress.md, T1).
/// </summary>
[Category("Slow")]
public class NewGameBuildsTests
{
    private const string Configuration = "Release";

    /// <summary>The folder name a created game's build props walk up for.</summary>
    private const string TheEnginesFolderName = "economicon";

    /// <summary>econ writes six small files; half a minute means something is stuck.</summary>
    private static readonly TimeSpan WriteTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    /// <summary>The game and the engine's core in Release take about a minute; five means something is stuck.</summary>
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(5));

    // econ.dll is beside these tests because this project references Economicon.Cli, so it is the one the
    // solution build produced in this configuration (EconProcessTests).
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    [Test]
    public async Task TheFolderItWrote_BuiltInRelease_ShipsTheEngineBesideTheGame()
    {
        using var engine = await RepoCopy.CreateFilesOnlyAsync();
        using var beside = ScratchFolder.CreateOutsideTheRepository();
        string? asTheGameLooksForIt = null;
        try
        {
            // The copy under the name the game walks up for, so the game finds the engine the way the
            // starter's own build props say it does and no -p:EngineRoot stands in for them.
            asTheGameLooksForIt = await LinkedFolder.AtAsync(
                Path.Combine(beside.Root, TheEnginesFolderName), engine.Root);
            var game = Path.Combine(beside.Root, "my-game");

            var written = await Command.RunAsync(
                beside.Root, WriteTimeout, "dotnet", Econ, "new-game", game, "--json");

            Assert.That(written.ExitCode, Is.Zero, written.Output);
            var files = JsonDocument.Parse(written.StandardOutput).RootElement.GetProperty("files")
                .EnumerateArray().Select(file => file.GetString()!).ToArray();
            Assert.That(files, Is.Not.Empty);
            Assert.That(
                files.Where(file => !File.Exists(Path.Combine(game, file))), Is.Empty,
                "econ named a file it did not write.");

            var build = await DotnetBuild.RunAsync(
                Path.Combine(game, "Game.slnx"),
                BuildTimeout,
                ["-c", Configuration, FixtureGame.BuiltRules]);

            Assert.That(build.Errors, Is.Empty, build.Output);
            Assert.That(build.ExitCode, Is.Zero, build.Output);
            var output = Path.Combine(game, "src", "Game", "bin", Configuration, FixtureProject.TargetFramework);
            Assert.Multiple(() =>
            {
                Assert.That(
                    Path.Combine(output, "Economicon.Core.dll"),
                    Does.Exist,
                    $"The game's {Configuration} output does not hold the engine it compiled against.");
                Assert.That(
                    Path.Combine(output, "game.dll"),
                    Does.Exist,
                    $"The game itself was not built into its {Configuration} output.");
            });

            // The game it wrote runs, which is the first thing the guide asks a reader to do: it loads the
            // engine beside it and says which engine that is.
            var run = await Command.RunAsync(
                game, WriteTimeout, "dotnet", Path.Combine(output, "game.dll"));

            Assert.That(run.ExitCode, Is.Zero, run.Output);
            Assert.That(run.StandardOutput, Does.Contain("engine contract v"));
        }
        finally
        {
            // Before the scratch folder goes: the link is one entry, and the folder it leads to is the
            // engine copy, which has its own disposal.
            LinkedFolder.Delete(asTheGameLooksForIt);
        }
    }
}
