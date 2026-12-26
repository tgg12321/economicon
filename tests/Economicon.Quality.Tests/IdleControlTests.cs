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

    /// <summary>What the stand-in game's kinds table asks for a workshop, and charges for one.</summary>
    private const int CostOfAWorkshop = 17;

    /// <summary>What the stand-in game's upgrades table asks for the upgrade a click picks.</summary>
    private const int CostOfAnUpgrade = 500;

    /// <summary>What the stand-in game earns every tick, so the tick that carries a buy earns as well.</summary>
    private const int EarnedEachTick = 2;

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
    /// A click's command runs at the next tick, and that tick is a tick of play like any other: the workshops'
    /// output reaches the market in it and the sale pays into the same purse the workshop's cost comes out of
    /// (IdleGame.Tests, <c>Buy_OnATickThatAlsoSells_TakesItsCostAndIsPaidThatTicksSales</c>). A purse check
    /// that allowed no earnings at all over that tick fires on a game that is working, and whether it fires
    /// turns on where the run happened to be paused, so it reddens CI on one run in several. The game here is
    /// stood in for so the purse readings are the test's own: it earns two coins every tick and charges the
    /// cost the kinds table shows.
    /// </summary>
    [Test]
    public async Task IdleControl_WhenTheTickThatCarriesTheBuyAlsoEarns_HoldsThePurseToWhatTheBuyCharged()
    {
        using var folder = ScratchFolder.Create();

        var driven = await DrivenByStandIns(folder, chargesForAWorkshop: CostOfAWorkshop);

        Assert.Multiple(() =>
        {
            Assert.That(driven.Output, Does.Not.Contain("the purse went from"), driven.Output);
            Assert.That(driven.ExitCode, Is.EqualTo(Held), driven.Output);
            Assert.That(driven.Output, Does.Contain("played, saved, carried on and hashed alike"));
        });
    }

    /// <summary>
    /// The bug the purse check is there for: a workshop the game stands without charging for it. Allowing the
    /// tick's own earnings must not allow that, which is what this holds - the same stand-in, charging
    /// nothing, and the check still fires.
    /// </summary>
    [Test]
    public async Task IdleControl_WhenAWorkshopIsStoodWithoutBeingChargedFor_ExitsRed_SayingWhatThePurseKept()
    {
        using var folder = ScratchFolder.Create();

        var driven = await DrivenByStandIns(folder, chargesForAWorkshop: 0);

        Assert.Multiple(() =>
        {
            Assert.That(driven.ExitCode, Is.EqualTo(Refused), driven.Output);
            Assert.That(driven.Output, Does.Contain("the purse went from"));
            Assert.That(driven.Output, Does.Contain($"a workshop costing {CostOfAWorkshop}"));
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

    /// <summary>
    /// The script driven over a game and a client that are both stood in for, so every purse reading it holds
    /// the game to is this test's own. The game serves a connection file, waits to be stopped and prints the
    /// report the script reads; the client answers each method off a little state it keeps in the run's own
    /// folder, earning <see cref="EarnedEachTick"/> coins in every tick that runs and charging
    /// <paramref name="chargesForAWorkshop"/> for the workshop a click asked for.
    /// </summary>
    private static Task<CommandResult> DrivenByStandIns(ScratchFolder folder, int chargesForAWorkshop) =>
        DrivenAsync(
            folder,
            "pwsh",
            WriteAGameThatOnlyServes(folder),
            timeoutSeconds: 60,
            econ: "pwsh",
            econAssembly: WriteAClientThatPlaysFromAState(folder, chargesForAWorkshop));

    /// <summary>
    /// A stand-in game: it serves a connection file out of its control folder, puts a save in the slot it was
    /// given, waits to be stopped, and prints the report the script reads of a run that played and saved. The
    /// tick it reports is the one the client left in the state beside it, so the carried-on run really reports
    /// a game further on than the save it loaded.
    /// </summary>
    private static string WriteAGameThatOnlyServes(ScratchFolder folder) =>
        folder.Write(
            "stand-in-serving-game.ps1",
            """
            $line = $args
            $control = $line[[array]::IndexOf($line, '--control') + 1]
            $null = New-Item -ItemType Directory -Force -Path $control
            Set-Content -LiteralPath (Join-Path $control 'control.json') -Value '{}' -NoNewline
            if ($line -contains '--save-slot') {
                $saves = $line[[array]::IndexOf($line, '--saves') + 1]
                $slot = $line[[array]::IndexOf($line, '--save-slot') + 1]
                Set-Content -LiteralPath (Join-Path $saves "slot-$slot.esav") -Value 'stand-in save' -NoNewline
            }

            $stop = Join-Path $control 'stop'
            $waited = [System.Diagnostics.Stopwatch]::StartNew()
            while (-not (Test-Path -LiteralPath $stop) -and $waited.Elapsed.TotalSeconds -lt 120) {
                Start-Sleep -Milliseconds 50
            }

            $tick = 0
            $state = Join-Path $control 'state.json'
            if (Test-Path -LiteralPath $state) {
                $tick = (Get-Content -LiteralPath $state -Raw | ConvertFrom-Json).tick
            }

            @{
                tick = $tick
                frames = 1
                gpuBackend = 'stand-in'
                saves = @{ written = 1; slots = @(@{ tick = $null }, @{ tick = 1 }) }
                readings = @{ bought = 1 }
                timeAway = @{ slot = 1; ticksRun = 1; ticksLeft = 0; refused = $null }
            } | ConvertTo-Json -Depth 6
            exit 0
            """);

    /// <summary>
    /// A stand-in for the client: each request is a process of its own, so what the game would hold is kept in
    /// a file beside the connection. Only what the script asks of a run is answered. Each row of the two
    /// tables carries the name content gave it first and its numbers after, the way the game publishes them
    /// (IdleGame.Presentation, KindRow and UpgradeRow), so a script reading a column short is handed the
    /// name here as well.
    /// </summary>
    private static string WriteAClientThatPlaysFromAState(ScratchFolder folder, int chargesForAWorkshop) =>
        folder.Write(
            "stand-in-client.ps1",
            $$"""
            $line = $args
            $method = $line[1]
            $run = $line[[array]::IndexOf($line, '--run') + 1]
            $statePath = Join-Path $run 'state.json'
            $state = if (Test-Path -LiteralPath $statePath) {
                Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
            }
            else {
                [pscustomobject]@{
                    tick = 0; purse = 0; owned = 1; bought = 0; owesAWorkshop = $false; owesAnUpgrade = $false
                }
            }

            function Step-ATick {
                $state.tick += 1
                $state.purse += {{EarnedEachTick}}
                if ($state.owesAWorkshop) {
                    $state.purse -= {{chargesForAWorkshop}}
                    $state.owned += 1
                    $state.owesAWorkshop = $false
                }

                if ($state.owesAnUpgrade) {
                    $state.purse -= {{CostOfAnUpgrade}}
                    $state.bought = 1
                    $state.owesAnUpgrade = $false
                }
            }

            $result = switch ($method) {
                'world:pause' { @{ tick = $state.tick } }
                'world:tick' { @{ tick = $state.tick } }
                'world:step' { Step-ATick; @{ tick = $state.tick } }
                'world:run-to' {
                    $to = [long]$line[[array]::IndexOf($line, '--tick') + 1]
                    while ($state.tick -lt $to) { Step-ATick }
                    @{ tick = $state.tick }
                }
                'world:state-hash' { @{ tick = $state.tick; stateHash = 'stand-in' } }
                'world:screenshot' {
                    $picture = Join-Path $run 'frame.png'
                    Set-Content -LiteralPath $picture -Value 'stand-in frame' -NoNewline
                    @{ path = $picture }
                }
                'ui:click' {
                    $widget = $line[[array]::IndexOf($line, '--widget') + 1]
                    if ($widget -eq 'idle.screens:buy-workshop') { $state.owesAWorkshop = $true }
                    if ($widget -eq 'idle.screens:buy-upgrade') { $state.owesAnUpgrade = $true }
                    @{ refusal = 'none' }
                }
                'ui:tree' {
                    @{
                        widgets = @(
                            @{
                                id = 'idle.screens:kinds'
                                rows = @{ rows = @(@{ cells = @(
                                    'a kind of workshop', $state.owned, {{CostOfAWorkshop}}) }) }
                            }
                            @{ id = 'idle.screens:workshops-purse'; text = "Coins: $($state.purse)" }
                            @{ id = 'idle.screens:upgrades-purse'; text = "Coins: $($state.purse)" }
                            @{
                                id = 'idle.screens:upgrades-table'
                                state = @{ selectedRow = 0 }
                                rows = @{ rows = @(@{ cells = @(
                                    'an upgrade', {{CostOfAnUpgrade}}, $state.bought) }) }
                            })
                    }
                }
                'host:stop' { @{ stopped = $true } }
                default { @{} }
            }

            $state | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $statePath -NoNewline

            # Last: the game reads the state as soon as it sees this file, and a state still being written reads
            # as no state at all (pull request run 51945206343).
            if ($method -eq 'host:stop') {
                Set-Content -LiteralPath (Join-Path $run 'stop') -Value 'stop' -NoNewline
            }

            @{ result = $result } | ConvertTo-Json -Depth 8
            """);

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
        ScratchFolder folder,
        string game,
        string assembly,
        int timeoutSeconds = 300,
        string econ = "dotnet",
        string? econAssembly = null) =>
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
                "-Econ", econ,
                "-EconAssembly", econAssembly ?? Econ,
                "-Into", folder.Root,
                "-RunFolder", folder.PathOf("runs"),
                "-Saves", folder.PathOf("saves"),
                "-PlayerFolder", folder.PathOf("player"),
                "-TimeoutSeconds", timeoutSeconds.ToString(CultureInfo.InvariantCulture),
            ]);
}
