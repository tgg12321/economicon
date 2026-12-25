// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// CI's driven run of the sample screen (<c>.github/sample-screen-control.ps1</c>), run the way CI runs it.
/// The step exists so every one of the three systems drives the five inputs the goal names over the control
/// API and reads what each did out of the tree after it (work/m5-sample-screen/goal.md, <i>Input on the next
/// frame</i>). The ways it could go green having driven nothing of the kind - a run that never served, one
/// whose inputs were all refused, one whose trees came from frames before the inputs, and one whose held
/// round ran ticks of its own - are tested here rather than left to one CI run to show.
/// </summary>
/// <remarks>
/// Slow, not fast: the run loads packs and makes a device, and every request is a process of its own, which
/// is tens of seconds and no fast test's to spend (.claude/rules/tests.md). The screen is drawn at the size
/// its layout file is written in, because its widgets carry that size and a smaller target covers the
/// table's own header, which one of the five inputs presses.
/// </remarks>
[Category("Slow")]
public class SampleScreenControlTests
{
    /// <summary>The two rounds the client drives, named as the trees it read are marked.</summary>
    private static readonly string[] Rounds = ["held at a tick", "running"];

    private const int Held = 0;
    private const int Refused = 1;

    /// <summary>A tick the screen reaches in a moment, and not one of the program's own defaults.</summary>
    private const int RunTick = 3;

    // The size the screen's layout file is written in. Not made smaller for these tests: the table's header
    // is covered on a target the screen does not fit in, and pressing it is one of the five inputs.
    private const int RunWidth = 1920;
    private const int RunHeight = 1080;

    /// <summary>How many trees the client reads per round: one before the inputs and one after each step.</summary>
    private const int TreesARound = 7;

    /// <summary>A device, a pack and some thirty client processes; six minutes means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(6));

    // Both are beside these tests because the project references the sample and the CLI, so they are the
    // ones the solution build produced in this configuration.
    private static readonly string Sample = Path.Combine(AppContext.BaseDirectory, "SampleScreen.Run.dll");
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private static readonly string Script =
        Path.Combine(Worktree.Root, ".github", "sample-screen-control.ps1");

    [Test]
    public async Task SampleScreenControl_OfADrivenRun_HoldsAndKeepsEveryTreeItRead()
    {
        using var folder = ScratchFolder.Create();

        var held = await DriveAsync(folder, "dotnet", Sample);

        var name = NameOnThisMachine();
        Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
        using var replies = JsonDocument.Parse(File.ReadAllText(folder.PathOf($"{name}.replies.json")));
        using var trees = JsonDocument.Parse(File.ReadAllText(folder.PathOf($"{name}.trees.json")));
        using var report = JsonDocument.Parse(File.ReadAllText(folder.PathOf($"{name}.json")));
        var asked = replies.RootElement.EnumerateArray().ToArray();
        var read = trees.RootElement.EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(folder.PathOf($"{name}.stdout.txt")), Is.True);
            Assert.That(File.Exists(folder.PathOf($"{name}.stderr.txt")), Is.True);

            // Every request the client made, in the order it made them, with the reply each one got.
            Assert.That(
                asked.Select(request => request.GetProperty("method").GetString()),
                Is.EqualTo(MethodsDriven()).AsCollection);
            Assert.That(asked.Select(request => request.GetProperty("exitCode").GetInt32()), Is.All.Zero);

            // The five inputs of both rounds reached their widget: a run whose every input was refused would
            // otherwise read as a run that drove them.
            Assert.That(RefusalsOfTheInputs(asked), Is.All.EqualTo("none"));

            // Every tree the client read, under the round and the input it followed, so the evidence of a
            // failure is the screen as it stood after each one.
            Assert.That(read, Has.Length.EqualTo(2 * TreesARound));
            Assert.That(
                read.Select(one => one.GetProperty("round").GetString()).Distinct(StringComparer.Ordinal),
                Is.EquivalentTo(Rounds));
            Assert.That(
                read.Select(one => one.GetProperty("tree").GetProperty("total").GetInt32()),
                Is.All.GreaterThan(1),
                "the widgets of the screen each tree holds");

            // What the whole step is about: each input's answer names an earlier frame than the tree read
            // after it was taken at. One frame earlier exactly is what the screen's own tests prove.
            Assert.That(FramesOfTheInputs(asked), Is.All.GreaterThan(0));

            // The report the run printed when the client stopped it, which says what was driven.
            Assert.That(report.RootElement.GetProperty("width").GetInt32(), Is.EqualTo(RunWidth));
            Assert.That(report.RootElement.GetProperty("height").GetInt32(), Is.EqualTo(RunHeight));
            Assert.That(held.StandardOutput, Does.Contain("trees read"), "what the log says it did");
        });
    }

    // A machine with no GPU driver, or a sample that refuses the line, serves nothing a client can reach. The
    // bug this catches is the worst one here: a system where injected input quietly did not run going green.
    [Test]
    public async Task SampleScreenControl_WhenTheRunServesNothing_ExitsRed_AndKeepsBothStreams()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, exitCode: 3);

        var refused = await DriveAsync(folder, "pwsh", standIn, timeoutSeconds: 20);

        var name = NameOnThisMachine();
        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("served nothing"));
            Assert.That(refused.Output, Does.Contain("cannot render"));
            Assert.That(File.ReadAllText(folder.PathOf($"{name}.stdout.txt")), Does.Contain("stand-in stdout"));
            Assert.That(File.ReadAllText(folder.PathOf($"{name}.stderr.txt")), Does.Contain("stand-in stderr"));
        });
    }

    /// <summary>
    /// The requests the script drives, in order: the pause, the five inputs of the held round with a tree
    /// read before them and after each, the tick, the resume, the same five again, the tick and the stop.
    /// </summary>
    private static string[] MethodsDriven() =>
    [
        "world:pause",
        .. OneRound(),
        "world:tick",
        "world:resume",
        .. OneRound(),
        "world:tick",
        "host:stop",
    ];

    // One round: a tree before any input, then each input with the tree read after it, and the keyboard given
    // to the table before the arrow key, which is the focused widget's own move.
    private static string[] OneRound() =>
    [
        "ui:tree",
        "ui:click", "ui:tree",
        "ui:sort", "ui:tree",
        "ui:navigate", "ui:tree",
        "ui:focus", "ui:tree",
        "ui:navigate", "ui:tree",
        "ui:type", "ui:tree",
    ];

    /// <summary>What the screen made of each of the ten inputs, which is 'none' where it reached the widget.</summary>
    private static string[] RefusalsOfTheInputs(JsonElement[] asked) =>
    [
        .. TheInputs(asked)
            .Where(result => result.TryGetProperty("refusal", out _))
            .Select(result => result.GetProperty("refusal").GetString()!),
    ];

    /// <summary>The frame each of the ten inputs was applied at.</summary>
    private static long[] FramesOfTheInputs(JsonElement[] asked) =>
        [.. TheInputs(asked).Select(result => result.GetProperty("frame").GetInt64())];

    // The replies to the inputs themselves: every method whose answer carries the frame it was applied at,
    // which is every UI method but the read of the tree.
    private static IEnumerable<JsonElement> TheInputs(JsonElement[] asked) =>
        asked
            .Where(request => request.GetProperty("method").GetString() is { } method
                && method.StartsWith("ui:", StringComparison.Ordinal)
                && !string.Equals(method, "ui:tree", StringComparison.Ordinal))
            .Select(request => request.GetProperty("reply").GetProperty("result"));

    private static string NameOnThisMachine() => $"screen-{ThisMachine.Trail}-control";

    /// <summary>
    /// A stand-in sample: it prints on both streams, serves nothing out of the run folder, and exits with
    /// the code given. Only what the script reads of a run that never served is pretended.
    /// </summary>
    private static string WriteStandIn(ScratchFolder folder, int exitCode) =>
        folder.Write(
            "stand-in-screen.ps1",
            """
            Write-Output 'stand-in stdout'
            [Console]::Error.WriteLine('stand-in stderr')
            exit EXIT
            """
                .Replace("EXIT", Text(exitCode), StringComparison.Ordinal));

    private static Task<CommandResult> DriveAsync(
        ScratchFolder folder, string sample, string assembly, int timeoutSeconds = 180) =>
        Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            [
                "-NoProfile",
                "-File",
                Script,
                "-Sample", sample,
                "-Assembly", assembly,
                "-Econ", "dotnet",
                "-EconAssembly", Econ,
                "-Into", folder.Root,
                "-RunFolder", folder.PathOf("run"),
                "-Tick", Text(RunTick),
                "-Width", Text(RunWidth),
                "-Height", Text(RunHeight),
                "-TimeoutSeconds", Text(timeoutSeconds),
            ]);

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
