// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What a game really builds against. A game references the engine by project path, and MSBuild strips the
/// configuration from a reference the solution being built does not hold, so the engine's own settings are the
/// only place a game's Release build can be made to compile against a Release engine.
/// </summary>
[Category("Slow")]
public class GameOutsideTheSolutionTests
{
    private const string Configuration = "Release";

    // A relative folder that holds no engine. As the game's own default it makes the second case fail unless
    // the engine root given from outside is honoured.
    private const string NoEngine = "no-engine-here";

    [Test]
    public async Task ReleaseBuild_WithTheEngineRootInTheGamesOwnProps_ShipsTheEngineBesideTheGame()
    {
        using var engine = await RepoCopy.CreateFilesOnlyAsync();

        await AssertTheGameBuildsAndShipsTheEngineAsync(engine, engine.Root);
    }

    // How engine goals build ../tradegame-game against a worktree: the root arrives as a global property,
    // which MSBuild passes down to the engine reference as well.
    [Test]
    public async Task ReleaseBuild_WithTheEngineRootGivenFromOutside_ShipsTheEngineBesideTheGame()
    {
        using var engine = await RepoCopy.CreateFilesOnlyAsync();

        await AssertTheGameBuildsAndShipsTheEngineAsync(
            engine, NoEngine, $"-p:EngineRoot={FixtureGame.EngineRootFor(engine.Root)}");
    }

    private static async Task AssertTheGameBuildsAndShipsTheEngineAsync(
        RepoCopy engine, string engineRootInTheGamesProps, params string[] extraArguments)
    {
        using var folder = ScratchFolder.Create();
        var solution = FixtureGame.Write(folder, engineRootInTheGamesProps);

        var build = await DotnetBuild.RunAsync(
            solution, FixtureGame.BuildTimeout, ["-c", Configuration, FixtureGame.BuiltRules, .. extraArguments]);

        Assert.That(build.Errors, Is.Empty, build.Output);
        Assert.That(build.ExitCode, Is.Zero, build.Output);
        Assert.That(
            Path.Combine(FixtureGame.OutputFolder(folder, Configuration), "Economicon.Core.dll"),
            Does.Exist,
            $"The game's {Configuration} output does not hold the engine it compiled against.");

        // The engine the game shipped has to be the copy's. If an EngineRoot ever reached the game from
        // somewhere else, it would quietly build another checkout and leave this folder unmade.
        Assert.That(
            Path.Combine(engine.PathOf("src/Economicon.Core"), "bin"),
            Does.Exist,
            "The game built an engine somewhere other than the copy it was pointed at.");

        // What the configuration is really for: the engine beside a Release game must be compiled with the
        // JIT's optimizer on. Only the game can tell, so it reads the mark off the assembly it loaded.
        var run = await Command.RunAsync(
            folder.Root, FixtureGame.RunTimeout, "dotnet", FixtureGame.AssemblyPath(folder, Configuration));

        Assert.That(run.ExitCode, Is.Zero, run.Output);
        Assert.That(
            run.StandardOutput,
            Does.Contain(FixtureGame.OptimisedEngineLine),
            $"The engine beside the {Configuration} game is not an optimised build.");
    }
}
