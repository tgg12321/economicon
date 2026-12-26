// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// What <c>econ new-game</c> really leaves behind: a folder that is green under its own gate against a copy
/// of the engine beside it - built in Release, its tests run, its guard scan clean - ships that engine with
/// the game, plays a world whose state can be read with no window open, and draws its screen to a picture.
/// The built econ writes the folder as a process, so the starter is read out of the binary a developer would
/// run and not out of this checkout (work/m7-new-game-guide/progress.md, T1).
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
    /// The created game's whole gate - the game, its tests and the engine's simulation half built in
    /// Release, then run - takes about three minutes; ten means something is stuck.
    /// </summary>
    private static readonly TimeSpan GateTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(10));

    /// <summary>Making a repository of the created folder is three git calls; half a minute is plenty.</summary>
    private static readonly TimeSpan GitTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    /// <summary>
    /// Drawing a frame opens a graphics device, reads a font and rasterizes its glyphs; two minutes means
    /// something is stuck.
    /// </summary>
    private static readonly TimeSpan PictureTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(2));

    /// <summary>The widgets the starter's layout file declares, which a drawn frame must hold.</summary>
    private static readonly string[] TheScreensWidgets =
        ["game:panel", "game:heading", "game:held", "game:things"];

    /// <summary>The widget the run is told to click, which is the one a click has something to do to.</summary>
    private const string TheTableOnTheScreen = "game:things";

    // econ.dll is beside these tests because this project references Economicon.Cli, so it is the one the
    // solution build produced in this configuration (EconProcessTests).
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    [Test]
    public async Task TheFolderItWrote_BuiltInRelease_ShipsTheEngine_PassesItsOwnGate_PlaysAWorld_AndDrawsItsScreen()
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

            // A repository of its own, which is what the guide's first step makes of the folder: the gate
            // reads the repository it is run in, and the created game's CI checks a repository too.
            await Git(game, "init", "--quiet", "--initial-branch", "main");
            await Git(game, "add", "--all");
            await Git(
                game, "-c", "user.name=Test", "-c", "user.email=test@example.invalid",
                "commit", "--quiet", "--message", "the game as econ new-game wrote it");

            // The created game's own gate, which is the whole of what the game asks of a build: it forwards
            // to the engine's, so this is the engine's build, tests and guard scan run over the game as its
            // author would run them. Full, because that is what the game's CI workflow runs.
            var gate = await Command.RunAsync(
                game, GateTimeout, "pwsh", "-NoProfile", "-File", Path.Combine("scripts", "check.ps1"), "-Full");

            Assert.That(gate.ExitCode, Is.Zero, gate.Output);
            Assert.That(
                gate.Output,
                Does.Contain("GREEN"),
                "the created game's own gate did not finish green.");
            Assert.That(
                gate.Output, Does.Contain("tests (all)"), "the created game's gate ran no tests at all.");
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

            // And the screen: asked for a picture instead of a window, the game draws the screen its own pack
            // declares to a file and says what it drew, so an agent sees exactly what a player would with no
            // window open (.claude/rules/visibility.md). The game's own program owns its main thread, which
            // is where a graphics device may be made on every system.
            var png = Path.Combine(game, "screen.png");
            var drew = await Command.RunAsync(
                game,
                PictureTimeout,
                "dotnet",
                Path.Combine(output, "game-run.dll"),
                "--picture", png, "--ticks", "7", "--size", "480x360", "--click", TheTableOnTheScreen);

            Assert.That(drew.ExitCode, Is.Zero, drew.Output);
            Assert.That(png, Does.Exist, drew.Output);

            // The whole line the game printed, so whoever runs this test with its output turned on reads the
            // screen the created game really drew rather than only what the assertions below look for.
            await TestContext.Out.WriteLineAsync(drew.StandardOutput);
            using var shown = JsonDocument.Parse(drew.StandardOutput);
            var screen = shown.RootElement.GetProperty("screen");
            var widgets = screen.GetProperty("tree").GetProperty("widgets").EnumerateArray()
                .Select(widget => widget.GetProperty("id").GetString())
                .ToArray();
            Assert.Multiple(() =>
            {
                Assert.That(
                    new FileInfo(png).Length, Is.GreaterThan(0), "the picture it wrote holds no bytes.");
                Assert.That(screen.GetProperty("screen").GetString(), Is.EqualTo("game:screen"));
                Assert.That(screen.GetProperty("widthInPixels").GetInt32(), Is.EqualTo(480));
                Assert.That(screen.GetProperty("heightInPixels").GetInt32(), Is.EqualTo(360));

                // Every widget of the layout is in what it drew, under the ID the pack gave it, which is what
                // a test and a mod name it by.
                Assert.That(TheScreensWidgets.Except(widgets, StringComparer.Ordinal), Is.Empty);

                // The words on it were really drawn: a screen whose glyphs never reached the GPU would hold
                // its widgets all the same and show a player nothing.
                Assert.That(screen.GetProperty("glyphsDrawn").GetInt32(), Is.GreaterThan(0));

                // And a widget named by its ID was really clicked, which is how an agent plays a game on this
                // engine with no window at all (.claude/rules/visibility.md).
                Assert.That(screen.GetProperty("clicked").GetString(), Is.EqualTo(TheTableOnTheScreen));
                Assert.That(
                    screen.GetProperty("clickRefused").GetString(),
                    Is.EqualTo("None"),
                    "the screen refused a click on a widget it was showing.");

                // And the screen was drawn from what the simulation published, not from the live world: the
                // number on it is the one the publication of that tick carried.
                Assert.That(
                    shown.RootElement.GetProperty("holds")[0].GetProperty("count").GetInt64(),
                    Is.GreaterThanOrEqualTo(7));
            });
        }
        finally
        {
            // Before the scratch folder goes: the link is one entry, and the folder it leads to is the
            // engine copy, which has its own disposal.
            LinkedFolder.Delete(asTheGameLooksForIt);
        }
    }

    // The author is named on the commit rather than taken from this machine's git configuration, which a CI
    // runner has none of.
    private static async Task Git(string folder, params string[] arguments)
    {
        var git = await Command.RunAsync(folder, GitTimeout, "git", arguments);
        Assert.That(git.ExitCode, Is.Zero, git.Output);
    }
}
