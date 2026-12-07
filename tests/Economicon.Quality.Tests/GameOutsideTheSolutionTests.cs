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

    [Test]
    public async Task ReleaseBuild_WithTheEngineRootInTheGamesOwnProps_ShipsTheEngineBesideTheGame()
    {
        using var engine = await RepoCopy.CreateAsync();

        await AssertTheGameBuildsAndShipsTheEngineAsync(engine.Root);
    }

    private static async Task AssertTheGameBuildsAndShipsTheEngineAsync(string engineRootInTheGamesProps)
    {
        using var folder = ScratchFolder.Create();
        var solution = FixtureGame.Write(folder, engineRootInTheGamesProps);

        var build = await DotnetBuild.RunAsync(solution, FixtureGame.BuildTimeout, "-c", Configuration);

        Assert.That(build.Errors, Is.Empty, build.Output);
        Assert.That(build.ExitCode, Is.Zero, build.Output);
        Assert.That(
            Path.Combine(FixtureGame.OutputFolder(folder, Configuration), "Economicon.Core.dll"),
            Does.Exist,
            $"The game's {Configuration} output does not hold the engine it compiled against.");
    }
}
