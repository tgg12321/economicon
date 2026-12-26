// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What <c>econ new-game</c> really leaves behind: a folder that builds in Release against a copy of the
/// engine beside it, ships that engine with the game, passes its own tests and plays a world whose state can
/// be read with no window open. The built econ writes the folder as a process, so the starter is read out of
/// the binary a developer would run and not out of this checkout (work/m7-new-game-guide/progress.md, T1).
/// </summary>
[Category("Slow")]
public class NewGameBuildsTests
{
    private const string Configuration = "Release";

    /// <summary>The folder name a created game's build props walk up for.</summary>
    private const string TheEnginesFolderName = "economicon";

    /// <summary>econ writes a score of small files; half a minute means something is stuck.</summary>
    private static readonly TimeSpan WriteTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    /// <summary>
    /// The game, its tests and the engine's simulation half in Release take about two minutes; eight means
    /// something is stuck.
    /// </summary>
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(8));

    /// <summary>The created game has a handful of tests; five minutes means something is stuck.</summary>
    private static readonly TimeSpan TestTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(5));

    // econ.dll is beside these tests because this project references Economicon.Cli, so it is the one the
    // solution build produced in this configuration (EconProcessTests).
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    [Test]
    public async Task TheFolderItWrote_BuiltInRelease_ShipsTheEngine_PassesItsTests_AndPlaysAWorld()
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

            var solution = Path.Combine(game, "Game.slnx");
            var build = await DotnetBuild.RunAsync(
                solution, BuildTimeout, ["-c", Configuration, FixtureGame.BuiltRules]);

            Assert.That(build.Errors, Is.Empty, build.Output);
            Assert.That(build.ExitCode, Is.Zero, build.Output);
            var output = Path.Combine(
                game, "src", "Game.Run", "bin", Configuration, FixtureProject.TargetFramework);
            Assert.Multiple(() =>
            {
                Assert.That(
                    Path.Combine(output, "Economicon.Core.dll"),
                    Does.Exist,
                    $"The game's {Configuration} output does not hold the engine it compiled against.");
                Assert.That(
                    Path.Combine(output, "game.dll"),
                    Does.Exist,
                    $"The game's simulation was not built into its {Configuration} output.");
                Assert.That(
                    Path.Combine(output, "pack", "pack.json"),
                    Does.Exist,
                    "The game's own content pack does not travel beside its binaries.");
            });

            // The game's own tests, which a reader runs before changing anything: the starter ships a test
            // project that really runs, and the system it tests really gains what the pack says.
            var tested = await Command.RunAsync(
                game,
                TestTimeout,
                "dotnet",
                ["test", solution, "-c", Configuration, "--no-build", "--nologo",
                 DotnetBuild.AtMostTheHelpersAllowed]);

            Assert.That(tested.ExitCode, Is.Zero, tested.Output);
            Assert.That(tested.Output, Does.Contain("Passed!"));

            // The game it wrote runs, which is the first thing the guide asks a reader to do: it plays its
            // world with no window and prints what the world came to.
            var run = await Command.RunAsync(
                game, WriteTimeout, "dotnet", Path.Combine(output, "game-run.dll"), "--ticks", "7");

            Assert.That(run.ExitCode, Is.Zero, run.Output);
            using var played = JsonDocument.Parse(run.StandardOutput);
            var held = played.RootElement.GetProperty("holds")[0];
            Assert.Multiple(() =>
            {
                Assert.That(played.RootElement.GetProperty("ticks").GetInt64(), Is.EqualTo(7));
                Assert.That(held.GetProperty("id").GetString(), Is.EqualTo("game:first-thing"));

                // The pack says one a tick, so seven ticks hold seven: the number comes from the content and
                // not from the code, which is what a reader is meant to change first.
                Assert.That(held.GetProperty("count").GetInt64(), Is.EqualTo(7));
            });

            // And the engine's own tool reads the game's pack: a game's content is a pack like any mod's, and
            // the pack carries the code that says what fields its defs have, so econ loads and checks it
            // without the game running (.claude/rules/visibility.md).
            var pack = Path.Combine(output, "pack");
            var validated = await Command.RunAsync(
                game, WriteTimeout, "dotnet", Econ, "content", "validate", pack, "--json");

            Assert.That(validated.ExitCode, Is.Zero, validated.Output);
            using var read = JsonDocument.Parse(validated.StandardOutput);
            Assert.Multiple(() =>
            {
                Assert.That(
                    read.RootElement.GetProperty("ok").GetBoolean(), Is.True, validated.StandardOutput);
                Assert.That(
                    read.RootElement.GetProperty("defsChecked").GetBoolean(),
                    Is.True,
                    "econ read the game's pack without the def types its own code declares.");
            });

            // The one def of the pack, printed by its ID: what an agent reads to see the numbers a run is
            // playing on, with the file and line each came from.
            var printed = await Command.RunAsync(
                game,
                WriteTimeout,
                "dotnet",
                Econ, "content", "def", "--id", "game:first-thing", pack, "--json");

            Assert.That(printed.ExitCode, Is.Zero, printed.Output);
            using var def = JsonDocument.Parse(printed.StandardOutput);
            var fields = def.RootElement.GetProperty("def").GetProperty("fields").GetProperty("shown")
                .EnumerateArray().ToDictionary(
                    field => field.GetProperty("path").GetString()!,
                    field => field.GetProperty("value").GetString()!,
                    StringComparer.Ordinal);
            Assert.Multiple(() =>
            {
                Assert.That(def.RootElement.GetProperty("def").GetProperty("type").GetString(),
                    Is.EqualTo("game:thing"));
                Assert.That(fields["gainedPerTick"], Is.EqualTo("1"));
            });
        }
        finally
        {
            // Before the scratch folder goes: the link is one entry, and the folder it leads to is the
            // engine copy, which has its own disposal.
            LinkedFolder.Delete(asTheGameLooksForIt);
        }
    }
}
