// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// CI's driven game of the idle sample (<c>.github/idle-control.ps1</c>), run the way CI runs it: the game
/// started with <c>--control</c> behind a hidden window and played from a new game to a saved game carried
/// on, by widget ID alone, over the control API with the client that ships
/// (work/m7-idle-game/goal.md, <i>Agents can play it</i>). The ways it could go green having played nothing
/// of the kind - a run that never served, one that answered nothing, one whose save never reached its slot
/// and one that printed no report - are tested here rather than left to one CI run to show.
/// </summary>
/// <remarks>
/// Slow, not fast: three runs of the game load packs and make a device, and every request is a process of
/// its own, which is minutes and no fast test's to spend (.claude/rules/tests.md).
/// </remarks>
[Category("Slow")]
public class IdleControlTests
{
    private const int Held = 0;
    private const int Refused = 1;

    /// <summary>The three runs the script drives, which are what every file it leaves is named after.</summary>
    private static readonly string[] Runs = ["played", "carried-on", "live"];

    /// <summary>
    /// Every click the new game was given, in order: the way to the market, the standing order, the way back,
    /// the workshop, the way to the upgrades, the row the pointer picks, the upgrade, the way back and the
    /// save. Each is a widget ID the base pack's own layout gave.
    /// </summary>
    private static readonly string[] ClicksDriven =
    [
        "idle.screens:workshops-to-market",
        "idle.screens:switch-auto-sell",
        "idle.screens:market-to-workshops",
        "idle.screens:buy-workshop",
        "idle.screens:workshops-to-upgrades",
        "idle.screens:upgrades-table",
        "idle.screens:buy-upgrade",
        "idle.screens:upgrades-to-workshops",
        "idle.screens:save-game",
    ];

    /// <summary>Three runs of a game, each with a device and a score of client processes.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(15));

    // Both are beside these tests because the project references the game and the CLI, so they are the ones
    // the solution build produced in this configuration.
    private static readonly string Game = Path.Combine(AppContext.BaseDirectory, "IdleGame.Run.dll");
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private static readonly string Script = Path.Combine(Worktree.Root, ".github", "idle-control.ps1");

    /// <summary>
    /// The whole of what the goal asks for, in one driven game: a new game bought up and saved by widget ID,
    /// the program stopped, the same slot loaded again, the ticks it missed run, and the game played on -
    /// with the state the carried-on game reached held against the state the same game reaches by playing
    /// those ticks.
    /// </summary>
    [Test]
    public async Task IdleControl_DrivenAsCiDrivesIt_PlaysTheGameSavesItAndCarriesItOn()
    {
        using var folder = ScratchFolder.Create();

        var played = await DrivenAsync(folder, "dotnet", Game);

        Assert.That(played.ExitCode, Is.EqualTo(Held), played.Output);
        var requests = RepliesOf(folder, "played");
        using var report = JsonDocument.Parse(File.ReadAllText(folder.PathOf($"{NameOf("carried-on")}.json")));
        var away = report.RootElement.GetProperty("timeAway");
        Assert.Multiple(() =>
        {
            // What each run left: a picture of the frame it was holding, the report it printed, every
            // request with the reply it got, and both its streams.
            foreach (var run in Runs)
            {
                Assert.That(new FileInfo(folder.PathOf($"{NameOf(run)}.png")).Length, Is.GreaterThan(0), run);
                Assert.That(new FileInfo(folder.PathOf($"{NameOf(run)}.json")).Length, Is.GreaterThan(0), run);
                Assert.That(File.Exists(folder.PathOf($"{NameOf(run)}.replies.json")), Is.True, run);
                Assert.That(File.Exists(folder.PathOf($"{NameOf(run)}.stdout.txt")), Is.True, run);
                Assert.That(File.Exists(folder.PathOf($"{NameOf(run)}.stderr.txt")), Is.True, run);
            }

            // The game was played by widget ID and by nothing else: every input the new game was given is a
            // click on a widget the base pack's layout names.
            Assert.That(
                requests.Where(IsAClick).Select(WidgetOf),
                Is.EqualTo(ClicksDriven).AsCollection);
            Assert.That(
                requests.Select(request => request.GetProperty("exitCode").GetInt32()),
                Is.All.Zero,
                "every request of the played run");

            // The time away was really run, and the state it reached is the state the same game reaches by
            // playing those ticks, which the script holds the two hashes to.
            Assert.That(away.GetProperty("ticksRun").GetInt64(), Is.GreaterThan(0), "the ticks it missed");
            Assert.That(away.GetProperty("ticksLeft").GetInt64(), Is.Zero);
            Assert.That(played.Output, Does.Contain("hashes"), "the two hashes in the log");
            Assert.That(played.Output, Does.Contain("played, saved, carried on and hashed alike"));
        });
    }

    /// <summary>
    /// A machine with no GPU driver, or a game that refuses the line, serves nothing a client can reach. The
    /// bug this catches is the worst one here: a platform where the game quietly did not run going green.
    /// </summary>
    [Test]
    public async Task IdleControl_WhenTheGameServesNothing_ExitsRed_AndKeepsBothStreams()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteAGameThatCannotRender(folder);

        var refused = await DrivenAsync(folder, "pwsh", standIn, timeoutSeconds: 20);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("served nothing"));
            Assert.That(refused.Output, Does.Contain("cannot render"));
            Assert.That(
                File.ReadAllText(folder.PathOf($"{NameOf("played")}.stdout.txt")),
                Does.Contain("stand-in stdout"));
            Assert.That(
                File.ReadAllText(folder.PathOf($"{NameOf("played")}.stderr.txt")),
                Does.Contain("stand-in stderr"));
        });
    }

    /// <summary>
    /// A run that leaves a connection file and then answers nothing: every request is refused, no save ever
    /// reaches its slot and nothing it printed can be read as a report. Each of those is a reason of its own
    /// and a red exit, so a run that served and played nothing cannot pass for a game that was played.
    /// </summary>
    [Test]
    public async Task IdleControl_WhenTheGameAnswersNothingItServed_ExitsRed_NamingEachReason()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteAGameThatAnswersNothing(folder);

        var refused = await DrivenAsync(folder, "pwsh", standIn, timeoutSeconds: 15);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("'world:pause' of the played run was refused"));
            Assert.That(refused.Output, Does.Contain("no save reached slot 1"));
            Assert.That(refused.Output, Does.Contain("printed no report that can be read"));
        });
    }

    /// <summary>The name every file of one run is left under, which carries the system and architecture.</summary>
    private static string NameOf(string run) => $"idle-{ThisMachine.Trail}-{run}";

    private static JsonElement[] RepliesOf(ScratchFolder folder, string run)
    {
        using var replies = JsonDocument.Parse(File.ReadAllText(folder.PathOf($"{NameOf(run)}.replies.json")));
        return [.. replies.RootElement.EnumerateArray().Select(request => request.Clone())];
    }

    private static bool IsAClick(JsonElement request) =>
        string.Equals(request.GetProperty("method").GetString(), "ui:click", StringComparison.Ordinal);

    /// <summary>The widget a click named, which the script passes as the method's own argument.</summary>
    private static string? WidgetOf(JsonElement request) =>
        request.GetProperty("takes").EnumerateArray().Last().GetString();

    /// <summary>
    /// A stand-in game: it prints on both streams, serves nothing out of its run folder, and exits with the
    /// code the game exits with on a machine that cannot render. Only what the script reads of a run that
    /// never served is pretended.
    /// </summary>
    private static string WriteAGameThatCannotRender(ScratchFolder folder) =>
        folder.Write(
            "stand-in-game.ps1",
            """
            Write-Output 'stand-in stdout'
            [Console]::Error.WriteLine('stand-in stderr')
            exit 3
            """);

    /// <summary>
    /// A stand-in game that serves: it writes the connection file a client looks for, answers nothing at all,
    /// prints something no report can be read from, and leaves on its own.
    /// </summary>
    private static string WriteAGameThatAnswersNothing(ScratchFolder folder) =>
        folder.Write(
            "stand-in-serve.ps1",
            """
            $line = $args
            $control = $line[[array]::IndexOf($line, '--control') + 1]
            $null = New-Item -ItemType Directory -Force -Path $control
            Set-Content -LiteralPath (Join-Path $control 'control.json') -Value '{}'
            Write-Output 'no report here'
            Start-Sleep -Seconds 30
            exit 0
            """);

    private static Task<CommandResult> DrivenAsync(
        ScratchFolder folder, string game, string assembly, int timeoutSeconds = 300) =>
        Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            [
                "-NoProfile",
                "-File",
                Script,
                "-Game", game,
                "-Assembly", assembly,
                "-Econ", "dotnet",
                "-EconAssembly", Econ,
                "-Into", folder.Root,
                "-RunFolder", folder.PathOf("runs"),
                "-Saves", folder.PathOf("saves"),
                "-PlayerFolder", folder.PathOf("player"),
                "-TimeoutSeconds", timeoutSeconds.ToString(CultureInfo.InvariantCulture),
            ]);
}
