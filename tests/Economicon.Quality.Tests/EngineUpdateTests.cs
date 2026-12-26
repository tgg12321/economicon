// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// A game moved from one engine commit to a later one, the way <c>docs/guide/updating-the-engine.md</c> says
/// to move it: a game created beside an engine checkout pins that checkout's commit, builds and passes its
/// own tests; the engine then gains a commit that changes the shared settings every game on it imports; the
/// game's pin moves to that commit, and the game builds and passes its tests again, now carrying the later
/// engine's settings and playing the world it played before
/// (work/m7-new-game-guide/goal.md, <i>Updating the engine</i>).
/// </summary>
[Category("Slow")]
public class EngineUpdateTests
{
    /// <summary>The folder name a created game's build props walk up for.</summary>
    private const string TheEnginesFolderName = "economicon";

    /// <summary>The one file the game's CI reads to find the engine it checks the game against.</summary>
    private const string ThePinFile = "engine-version.txt";

    /// <summary>
    /// The engine's shared settings name no version, so every assembly built with them - the engine's and the
    /// game's alike - carries the version the SDK gives an assembly that was given none.
    /// </summary>
    private static readonly Version TheVersionOfAnAssemblyGivenNone = new(1, 0, 0, 0);

    /// <summary>
    /// What the later engine's shared settings name, which is how this test sees that the game was really
    /// rebuilt against the later engine and not against the one it was created beside.
    /// </summary>
    private const string TheLaterEnginesVersion = "1.1.0";

    private static readonly Version TheLaterEnginesAssemblyVersion = new(1, 1, 0, 0);

    /// <summary>The line of the engine's shared settings the later engine's version is put after.</summary>
    private const string TheSharedSettingsLanguageLine = "<LangVersion>latest</LangVersion>";

    /// <summary>The game is built in the configuration a developer gets by typing no configuration at all.</summary>
    private const string Configuration = "Debug";

    /// <summary>The ticks the game is played for, before the move and after, to compare the two worlds.</summary>
    private const string Ticks = "7";

    /// <summary>econ writes a score of small files, and a game plays seven ticks; half a minute is plenty.</summary>
    private static readonly TimeSpan WriteTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    /// <summary>One git call that reads or makes a commit.</summary>
    private static readonly TimeSpan GitTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    /// <summary>
    /// The game, its tests and the engine's simulation half, its host, its renderer and its interface, built
    /// from nothing; ten minutes means something is stuck. The second build is from nothing too: a change to
    /// the engine's shared settings is an input of every project that imports them.
    /// </summary>
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(10));

    // econ.dll is beside these tests because this project references Economicon.Cli, so it is the one the
    // solution build produced in this configuration (EconProcessTests).
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    [Test]
    public async Task AGamePinnedToOneEngineCommit_MovedToALaterOne_BuildsAndPassesItsTestsAgainstBoth()
    {
        using var engine = await RepoCopy.CreateAsync();
        using var beside = ScratchFolder.CreateOutsideTheRepository();
        string? asTheGameLooksForIt = null;
        try
        {
            // The engine under the name a created game walks up for, so the game finds it the way a reader's
            // folder does and no -p:EngineRoot stands in for its own build props (NewGameBuildsTests).
            asTheGameLooksForIt = await LinkedFolder.AtAsync(
                Path.Combine(beside.Root, TheEnginesFolderName), engine.Root);
            var engineAsCreatedBeside = await HeadOfAsync(engine.Root);
            var game = Path.Combine(beside.Root, "my-game");

            var written = await Command.RunAsync(
                beside.Root, WriteTimeout, "dotnet", Econ, "new-game", game, "--json");

            Assert.That(written.ExitCode, Is.Zero, written.Output);
            Assert.That(
                await PinnedInAsync(game),
                Is.EqualTo(engineAsCreatedBeside),
                "the created game is pinned to a commit other than the engine it was created beside.");

            var beforeTheMove = await BuiltTestedAndPlayedAsync(game, "the engine it was created beside");
            Assert.That(
                VersionOfTheEngineBuiltInto(game),
                Is.EqualTo(TheVersionOfAnAssemblyGivenNone),
                "the engine the game was created beside already names a version of its own, so this test "
                + "cannot tell the two engines apart by the one the later engine names.");

            // A later engine: one commit changing the shared settings every game on this engine imports.
            // Those settings are the half of an engine update a game cannot see in its own files - the
            // analyzers, the warnings, the package versions and the target framework all arrive through them.
            engine.Replace(
                Path.Combine("quality", "Economicon.props"),
                TheSharedSettingsLanguageLine,
                $"{TheSharedSettingsLanguageLine}\n    <Version>{TheLaterEnginesVersion}</Version>");
            var laterEngine = await engine.CommitAsync("a later engine, whose shared settings name a version");

            Assert.That(laterEngine, Is.Not.EqualTo(engineAsCreatedBeside));

            // The move itself, which the guide's page says is this one file: the checkout beside the game is
            // already at the later commit, and the pin is what the game's CI reads to agree with it.
            await File.WriteAllTextAsync(Path.Combine(game, ThePinFile), laterEngine + "\n");

            var afterTheMove = await BuiltTestedAndPlayedAsync(game, "the later engine");

            Assert.Multiple(() =>
            {
                // The later engine's shared settings really reached both halves of the build: the engine
                // assembly the game compiled against, and the game's own simulation, which imports them too.
                Assert.That(
                    VersionOfTheEngineBuiltInto(game),
                    Is.EqualTo(TheLaterEnginesAssemblyVersion),
                    "the game was rebuilt against an engine that is not the one its pin now names.");
                Assert.That(
                    VersionOfTheGameBuiltIn(game),
                    Is.EqualTo(TheLaterEnginesAssemblyVersion),
                    "the game's own code did not take the later engine's shared settings.");

                // And the move changed nothing about what the game does: the same ticks and the same counts.
                Assert.That(
                    afterTheMove,
                    Is.EqualTo(beforeTheMove),
                    "the game played a different world after the engine moved under it.");
            });
        }
        finally
        {
            // Before the scratch folder goes: the link is one entry, and the folder it leads to is the engine
            // copy, which has its own disposal.
            LinkedFolder.Delete(asTheGameLooksForIt);
        }
    }

    // Builds the game, runs its own tests and plays it, and answers the one line the run printed, so the
    // caller can hold two engines to the same world.
    private static async Task<string> BuiltTestedAndPlayedAsync(string game, string against)
    {
        var built = await DotnetBuild.RunAsync(Path.Combine(game, "Game.slnx"), BuildTimeout);

        Assert.That(built.ExitCode, Is.Zero, $"the game did not build against {against}.{built.Output}");

        var tested = await Command.RunAsync(
            game,
            BuildTimeout,
            "dotnet",
            "test", "Game.slnx", "--no-build", "--nologo", DotnetBuild.AtMostTheHelpersAllowed);

        Assert.That(tested.ExitCode, Is.Zero, $"the game's own tests failed against {against}.{tested.Output}");

        var played = await Command.RunAsync(
            game, WriteTimeout, "dotnet", Path.Combine(OutputOf(game), "game-run.dll"), "--ticks", Ticks);

        Assert.That(played.ExitCode, Is.Zero, played.Output);
        await TestContext.Out.WriteLineAsync($"against {against}: {played.StandardOutput.Trim()}");
        return played.StandardOutput.Trim();
    }

    private static string OutputOf(string game) =>
        Path.Combine(game, "src", "Game.Run", "bin", Configuration, FixtureProject.TargetFramework);

    // The engine assembly the game's own program was built against, which travels beside its binaries.
    private static Version VersionOfTheEngineBuiltInto(string game) =>
        AssemblyName.GetAssemblyName(Path.Combine(OutputOf(game), "Economicon.Core.dll")).Version!;

    private static Version VersionOfTheGameBuiltIn(string game) =>
        AssemblyName.GetAssemblyName(Path.Combine(OutputOf(game), "game.dll")).Version!;

    private static async Task<string> PinnedInAsync(string game) =>
        (await File.ReadAllTextAsync(Path.Combine(game, ThePinFile))).Trim();

    private static async Task<string> HeadOfAsync(string repository)
    {
        var git = await Command.RunAsync(repository, GitTimeout, "git", "rev-parse", "HEAD");

        Assert.That(git.ExitCode, Is.Zero, git.Output);
        return git.StandardOutput.Trim();
    }
}
