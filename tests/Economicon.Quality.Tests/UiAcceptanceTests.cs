// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The milestone's one driven run of everything a game shows (<c>.github/ui-acceptance.ps1</c>), run the way
/// CI runs it: the sample screen's five inputs and, over the sample scene's running screen, the development
/// tools that read a run - the console, the inspector, the plots and the profiler view - each reached by
/// widget ID over the control API (work/m5-acceptance/goal.md, <i>Done when</i>, "End to end by widget ID").
/// The ways it could go green having driven nothing of the kind - a run that never served, one whose inputs
/// were all refused, and one whose trees came from frames before the inputs - are tested here rather than
/// left to one CI run to show.
/// </summary>
/// <remarks>
/// Slow, not fast: two runs load packs and make a device, and every request is a process of its own, which is
/// a minute and no fast test's to spend (.claude/rules/tests.md). Each screen is driven at the size its own
/// layout needs: the sample screen at the size its layout file is written in, because a smaller target covers
/// the table header one input presses, and the tools at a size that holds their whole panel, because a tool
/// left under its neighbour refuses a click by ID as covered.
/// </remarks>
[Category("Slow")]
public class UiAcceptanceTests
{
    /// <summary>The two runs the script makes, named as the files each leaves behind are.</summary>
    private static readonly string[] TheTwoRuns = ["screen", "tools"];

    private const int Held = 0;
    private const int Refused = 1;

    /// <summary>A tick each run reaches in a moment, and not one of the programs' own defaults.</summary>
    private const int ScreenTick = 3;
    private const int SceneTick = 3;

    // The size the sample screen's layout file is written in. Not made smaller: the table's header is covered
    // on a target the screen does not fit in, and pressing it is one of the five inputs.
    private const int ScreenWidth = 1920;
    private const int ScreenHeight = 1080;

    // And the size the tools are driven at, which is the script's own default, for the same reason.
    private const int SceneWidth = 2560;
    private const int SceneHeight = 1440;

    /// <summary>Two devices, two packs and some seventy client processes; ten minutes means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(10));

    // All three are beside these tests because the project references both samples and the CLI, so they are
    // the ones the solution build produced in this configuration.
    private static readonly string Screen = Path.Combine(AppContext.BaseDirectory, "SampleScreen.Run.dll");
    private static readonly string Scene = Path.Combine(AppContext.BaseDirectory, "SampleScene.Run.dll");
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private static readonly string Script = Path.Combine(Worktree.Root, ".github", "ui-acceptance.ps1");

    [Test]
    public async Task UiAcceptance_OfADrivenRunOfBothSamples_HoldsAndKeepsEveryReplyAndTree()
    {
        using var folder = ScratchFolder.Create();

        var held = await DriveAsync(folder, "dotnet", Screen, "dotnet", Scene);

        Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
        var screen = Kept(folder, "screen");
        var tools = Kept(folder, "tools");
        Assert.Multiple(() =>
        {
            // Every request of each run, in the order it was made, with the reply it got, and every tree
            // read under the step it followed: the evidence a failure is read from.
            Assert.That(
                screen.Methods, Is.EqualTo(TheScreensMethods()).AsCollection, "the sample screen's own run");
            Assert.That(screen.Trees, Has.Length.EqualTo(7), "a tree before the inputs and one after each");
            Assert.That(tools.Methods, Is.Not.Empty, "the tools' own run");
            Assert.That(tools.Trees, Has.Length.EqualTo(19), "a tree after every drive of the four tools");
            Assert.That(screen.ExitCodes, Is.All.Zero);
            Assert.That(tools.ExitCodes, Is.All.Zero);

            // Both runs reached their widgets: a run whose every input was refused would otherwise read as a
            // run that drove them.
            Assert.That(screen.Refusals, Is.All.EqualTo("none"));
            Assert.That(tools.Refusals, Is.All.EqualTo("none"));

            // And what the whole step is about: each input's answer names an earlier frame than the tree read
            // after it was taken at. One frame earlier exactly is what the screens' own tests prove.
            Assert.That(screen.Frames, Is.All.GreaterThan(0));
            Assert.That(tools.Frames, Is.All.GreaterThan(0));

            Assert.That(screen.Report.GetProperty("width").GetInt32(), Is.EqualTo(ScreenWidth));
            Assert.That(screen.Report.GetProperty("height").GetInt32(), Is.EqualTo(ScreenHeight));
            Assert.That(tools.Report.GetProperty("width").GetInt32(), Is.EqualTo(SceneWidth));
            Assert.That(
                tools.Report.GetProperty("toolsGlyphsDrawn").GetInt32(),
                Is.GreaterThan(0),
                "the key the tools' pack binds opened them over the scene");
        });
    }

    /// <summary>
    /// What the script says it drove, screen and tool by tool: one of the milestone's list left undriven is a
    /// failure with a name in the log rather than a silence a reader of a CI log has to notice.
    /// </summary>
    [Test]
    public async Task UiAcceptance_OfADrivenRun_NamesWhatItDroveOnEachToolOfTheList()
    {
        using var folder = ScratchFolder.Create();

        var held = await DriveAsync(folder, "dotnet", Screen, "dotnet", Scene);

        Assert.Multiple(() =>
        {
            Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
            Assert.That(
                held.StandardOutput,
                Does.Contain("the sample screen:")
                    .And.Contain("the console:")
                    .And.Contain("the inspector:")
                    .And.Contain("the plots:")
                    .And.Contain("the profiler view:"));
        });
    }

    // A machine with no GPU driver, or a sample that refuses the line, serves nothing a client can reach. The
    // bug this catches is the worst one here: a system where injected input quietly did not run going green.
    [Test]
    public async Task UiAcceptance_WhenNeitherRunServes_ExitsRed_AndKeepsBothStreamsOfBoth()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, exitCode: 3);

        var refused = await DriveAsync(folder, "pwsh", standIn, "pwsh", standIn, timeoutSeconds: 20);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("served nothing"));
            Assert.That(refused.Output, Does.Contain("cannot render"));
            foreach (var run in TheTwoRuns)
            {
                Assert.That(
                    File.ReadAllText(folder.PathOf($"{NameOf(run)}.stdout.txt")), Does.Contain("stand-in stdout"));
                Assert.That(
                    File.ReadAllText(folder.PathOf($"{NameOf(run)}.stderr.txt")), Does.Contain("stand-in stderr"));
            }
        });
    }

    /// <summary>
    /// The requests the script drives on the sample screen, in order: the pause, a tree before the inputs and
    /// one after each of the five, the keyboard given to the table before the arrow key, the tick that says
    /// the held run ran none of its own, and the stop.
    /// </summary>
    private static string[] TheScreensMethods() =>
    [
        "world:pause",
        "ui:tree",
        "ui:click", "ui:tree",
        "ui:sort", "ui:tree",
        "ui:navigate", "ui:tree",
        "ui:focus", "ui:tree",
        "ui:navigate", "ui:tree",
        "ui:type", "ui:tree",
        "world:tick",
        "host:stop",
    ];

    /// <summary>Everything one of the two runs left behind, read as a failure would be read.</summary>
    private static DrivenRun Kept(ScratchFolder folder, string run)
    {
        var name = NameOf(run);
        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(folder.PathOf($"{name}.stdout.txt")), Is.True, name);
            Assert.That(File.Exists(folder.PathOf($"{name}.stderr.txt")), Is.True, name);
        });

        var asked = JsonDocument.Parse(File.ReadAllText(folder.PathOf($"{name}.replies.json")))
            .RootElement.Clone().EnumerateArray().ToArray();
        var read = JsonDocument.Parse(File.ReadAllText(folder.PathOf($"{name}.trees.json")))
            .RootElement.Clone().EnumerateArray().ToArray();
        var report = JsonDocument.Parse(File.ReadAllText(folder.PathOf($"{name}.json"))).RootElement.Clone();
        return new DrivenRun(
            [.. asked.Select(request => request.GetProperty("method").GetString()!)],
            [.. asked.Select(request => request.GetProperty("exitCode").GetInt32())],
            [.. TheInputs(asked)
                .Where(result => result.TryGetProperty("refusal", out _))
                .Select(result => result.GetProperty("refusal").GetString()!)],
            [.. TheInputs(asked).Select(result => result.GetProperty("frame").GetInt64())],
            read,
            report);
    }

    // The replies to the inputs themselves: every method whose answer carries the frame it was applied at,
    // which is every UI method but the read of the tree.
    private static IEnumerable<JsonElement> TheInputs(JsonElement[] asked) =>
        asked
            .Where(request => request.GetProperty("method").GetString() is { } method
                && method.StartsWith("ui:", StringComparison.Ordinal)
                && !string.Equals(method, "ui:tree", StringComparison.Ordinal))
            .Select(request => request.GetProperty("reply").GetProperty("result"));

    private static string NameOf(string run) => $"ui-{ThisMachine.Trail}-{run}";

    /// <summary>
    /// A stand-in sample: it prints on both streams, serves nothing out of the run folder, and exits with the
    /// code given. Only what the script reads of a run that never served is pretended.
    /// </summary>
    private static string WriteStandIn(ScratchFolder folder, int exitCode) =>
        folder.Write(
            "stand-in-sample.ps1",
            """
            Write-Output 'stand-in stdout'
            [Console]::Error.WriteLine('stand-in stderr')
            exit EXIT
            """
                .Replace("EXIT", Text(exitCode), StringComparison.Ordinal));

    private static Task<CommandResult> DriveAsync(
        ScratchFolder folder,
        string screen,
        string screenAssembly,
        string scene,
        string sceneAssembly,
        int timeoutSeconds = 180) =>
        Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            [
                "-NoProfile",
                "-File",
                Script,
                "-Screen", screen,
                "-ScreenAssembly", screenAssembly,
                "-Scene", scene,
                "-SceneAssembly", sceneAssembly,
                "-Econ", "dotnet",
                "-EconAssembly", Econ,
                "-Into", folder.Root,
                "-RunFolder", folder.PathOf("runs"),
                "-ScreenTick", Text(ScreenTick),
                "-ScreenWidth", Text(ScreenWidth),
                "-ScreenHeight", Text(ScreenHeight),
                "-SceneTick", Text(SceneTick),
                "-SceneWidth", Text(SceneWidth),
                "-SceneHeight", Text(SceneHeight),
                "-TimeoutSeconds", Text(timeoutSeconds),
            ]);

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);

    /// <summary>What one driven run left behind, as the checks above read it.</summary>
    private sealed record DrivenRun(
        string[] Methods,
        int[] ExitCodes,
        string[] Refusals,
        long[] Frames,
        JsonElement[] Trees,
        JsonElement Report);
}
