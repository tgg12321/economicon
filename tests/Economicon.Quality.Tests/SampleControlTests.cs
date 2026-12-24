// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// CI's controlled run of the sample scene (<c>.github/sample-control.ps1</c>), run the way CI runs it. The
/// step exists so every machine with reference pictures is driven over the control API by the client that
/// ships and pictures the run both ways, at the specification those references were taken at
/// (work/m4-control-screenshots/goal.md). The ways it could go green having driven nothing of the kind - a
/// run that never served, one that pictured only one way, one whose picture shows an earlier tick than the
/// references, one whose steps moved no tick, and one reading an earlier run's pictures as its own - are
/// tested here rather than left to one CI run to show.
/// </summary>
/// <remarks>
/// Slow, not fast: the run loads packs and makes a device, and every request is a process of its own, which
/// is tens of seconds and no fast test's to spend (.claude/rules/tests.md). The picture is small, so what
/// costs time here is the processes and not the rendering.
/// </remarks>
[Category("Slow")]
public class SampleControlTests
{
    // Where the four pictures sit among the replies, in the order the client asked for them: the two of the
    // held frame, then the two of the frame it drove the run on to (MethodsDriven).
    private static readonly int[] PicturesTaken = [1, 2, 16, 17];

    private const int Held = 0;
    private const int Refused = 1;

    private const string BaseVariant = "base";
    private const string ModdedVariant = "modded";

    /// <summary>What the controlled run's files are marked with, and the view-mode picture's own word.</summary>
    private const string WindowBuild = "control";
    private const string ViewBuild = "controlview";

    // Small, and in sizes, a seed and a tick none of the sample's defaults would give, so a run that agrees
    // with them is the run this helper asked for. The references are 2560x1440 at tick 120; these tests are
    // about the helper, not the picture.
    private const int RunSeed = 3;
    private const int RunTick = 2;
    private const int RunWidth = 320;
    private const int RunHeight = 192;

    /// <summary>The ten steps the client drives, which the script holds to and no command line changes.</summary>
    private const int Steps = 10;

    /// <summary>A device, two packs and a score of client processes; four minutes means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(4));

    // Both are beside these tests because the project references the sample and the CLI, so they are the
    // ones the solution build produced in this configuration.
    private static readonly string Sample = Path.Combine(AppContext.BaseDirectory, "SampleScene.Run.dll");
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private static readonly string Script = Path.Combine(Worktree.Root, ".github", "sample-control.ps1");

    [TestCase(SampleControlTests.BaseVariant, TestName = "SampleControl_OfTheBaseVariant_HoldsAndKeepsWhatItDid")]
    [TestCase(SampleControlTests.ModdedVariant, TestName = "SampleControl_OfTheModdedVariant_HoldsAndKeepsWhatItDid")]
    public async Task SampleControl_OfAVariant_HoldsAndKeepsWhatItDid(string variant)
    {
        using var folder = ScratchFolder.Create();

        var held = await ControlAsync(folder, variant, "dotnet", Sample);

        var name = ThisMachine.SampleNamed(variant, WindowBuild);
        var viewName = ThisMachine.SampleNamed(variant, ViewBuild);
        Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
        using var replies = JsonDocument.Parse(File.ReadAllText(folder.PathOf($"{name}.replies.json")));
        using var report = JsonDocument.Parse(File.ReadAllText(folder.PathOf($"{name}.json")));
        var asked = replies.RootElement.EnumerateArray().ToArray();
        var scene = report.RootElement;
        Assert.Multiple(() =>
        {
            // Both ways of picturing a frame, each under a name the comparison helper finds, with the pair
            // the client took after driving the run on beside them.
            Assert.That(new FileInfo(folder.PathOf($"{name}.png")).Length, Is.GreaterThan(0));
            Assert.That(new FileInfo(folder.PathOf($"{viewName}.png")).Length, Is.GreaterThan(0));
            Assert.That(new FileInfo(folder.PathOf($"{name}.driven-on.png")).Length, Is.GreaterThan(0));
            Assert.That(new FileInfo(folder.PathOf($"{viewName}.driven-on.png")).Length, Is.GreaterThan(0));
            Assert.That(File.Exists(folder.PathOf($"{name}.stdout.txt")), Is.True);
            Assert.That(File.Exists(folder.PathOf($"{name}.stderr.txt")), Is.True);

            // Every request the client made, in the order it made them, with the reply each one got.
            Assert.That(
                asked.Select(request => request.GetProperty("method").GetString()),
                Is.EqualTo(MethodsDriven()).AsCollection);
            Assert.That(asked.Select(request => request.GetProperty("exitCode").GetInt32()), Is.All.Zero);

            // The run the client reached: held at the tick the references are taken at, stepped ten ticks on
            // from the pause and sent to a tick of the client's choosing.
            Assert.That(ShownTickOf(asked, index: 1), Is.GreaterThanOrEqualTo(RunTick));
            Assert.That(ShownTickOf(asked, index: 2), Is.EqualTo(ShownTickOf(asked, index: 1)));
            Assert.That(TickOf(asked, index: 13), Is.EqualTo(TickOf(asked, index: 0) + Steps));
            Assert.That(ShownTickOf(asked, index: 16), Is.GreaterThan(ShownTickOf(asked, index: 1)));

            // The report the run printed when the client stopped it, which says what was driven.
            Assert.That(scene.GetProperty("variant").GetString(), Is.EqualTo(variant));
            Assert.That(scene.GetProperty("seed").GetInt32(), Is.EqualTo(RunSeed));
            Assert.That(scene.GetProperty("width").GetInt32(), Is.EqualTo(RunWidth));
            Assert.That(scene.GetProperty("height").GetInt32(), Is.EqualTo(RunHeight));

            // What the owner's PC timing acceptance is read from (work/m4-control-screenshots/goal.md): each
            // picture's own reply says how long it took to reach disk and what the longest frame the run
            // completed while it was written cost, with no frame of it left untimed. The bug this catches is
            // a run that pictures a frame and says nothing about whether frames kept going while it did.
            Assert.That(
                PicturesTaken.Select(index => TookOf(asked, index)),
                Is.All.GreaterThan(0),
                "what each picture took");
            Assert.That(
                PicturesTaken.Select(index => UntimedFramesOf(asked, index)),
                Is.All.Zero,
                "frames left untimed");

            // What the log is read for: which backend drew it, the timing of each picture it took, and the
            // fingerprint of each compared picture, so a run of CI can be tied to the pictures it uploaded
            // without having the files to hand.
            Assert.That(held.StandardOutput, Does.Contain(scene.GetProperty("gpuBackend").GetString()!));
            Assert.That(held.StandardOutput, Does.Contain("longest frame"), "the timing in the log");
            Assert.That(held.StandardOutput, Does.Contain(Sha256Of(folder.PathOf($"{name}.png"))));
            Assert.That(held.StandardOutput, Does.Contain(Sha256Of(folder.PathOf($"{viewName}.png"))));
        });
    }

    // A machine with no GPU driver, or a sample that refuses the line, serves nothing a client can reach. The
    // bug this catches is the worst one here: a platform where control quietly did not run going green.
    [Test]
    public async Task SampleControl_WhenTheRunServesNothing_ExitsRed_AndKeepsBothStreams()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, exitCode: 3);

        var refused = await ControlAsync(folder, BaseVariant, "pwsh", standIn, timeoutSeconds: 20);

        var name = ThisMachine.SampleNamed(BaseVariant, WindowBuild);
        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("served nothing"));
            Assert.That(refused.Output, Does.Contain("cannot render"));
            Assert.That(File.ReadAllText(folder.PathOf($"{name}.stdout.txt")), Does.Contain("stand-in stdout"));
            Assert.That(File.ReadAllText(folder.PathOf($"{name}.stderr.txt")), Does.Contain("stand-in stderr"));
        });
    }

    // The bug this catches is the one that makes a whole run of the check meaningless: pictures left behind
    // by an earlier run read as this one's, so the comparison passes over frames nothing drew today.
    [Test]
    public async Task SampleControl_WhenAnEarlierRunsPicturesAreStillThere_ExitsRed_AndDoesNotReadThemAsThisRuns()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, exitCode: 3);
        var name = ThisMachine.SampleNamed(BaseVariant, WindowBuild);
        var viewName = ThisMachine.SampleNamed(BaseVariant, ViewBuild);
        folder.Write($"{name}.png", "a picture an earlier run left behind");
        folder.Write($"{viewName}.png", "and the view it pictured");

        var refused = await ControlAsync(folder, BaseVariant, "pwsh", standIn, timeoutSeconds: 20);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(File.Exists(folder.PathOf($"{name}.png")), Is.False, "the earlier picture was kept");
            Assert.That(File.Exists(folder.PathOf($"{viewName}.png")), Is.False, "the earlier view was kept");
        });
    }

    /// <summary>
    /// The requests the script drives, in order: the pause, both pictures of the held frame, ten steps, the
    /// tick, the state hash, the run to a tick, both pictures again and the stop.
    /// </summary>
    private static string[] MethodsDriven() =>
    [
        "world:pause",
        "world:screenshot",
        "world:screenshot",
        .. Enumerable.Repeat("world:step", Steps),
        "world:tick",
        "world:state-hash",
        "world:run-to",
        "world:screenshot",
        "world:screenshot",
        "host:stop",
    ];

    /// <summary>What one reply holds: the answer a served world writes is the method's own result.</summary>
    private static JsonElement ResultOf(JsonElement[] asked, int index) =>
        asked[index].GetProperty("reply").GetProperty("result");

    private static long TickOf(JsonElement[] asked, int index) =>
        ResultOf(asked, index).GetProperty("tick").GetInt64();

    private static long ShownTickOf(JsonElement[] asked, int index) =>
        ResultOf(asked, index).GetProperty("shownTick").GetInt64();

    private static double TookOf(JsonElement[] asked, int index) =>
        ResultOf(asked, index).GetProperty("tookMilliseconds").GetDouble();

    private static int UntimedFramesOf(JsonElement[] asked, int index) =>
        ResultOf(asked, index).GetProperty("framesUntimed").GetInt32();

    /// <summary>
    /// A stand-in sample: it prints on both streams, serves nothing out of the run folder, and exits with
    /// the code given. Only what the script reads of a run that never served is pretended.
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

    private static Task<CommandResult> ControlAsync(
        ScratchFolder folder,
        string variant,
        string sample,
        string assembly,
        int timeoutSeconds = 180) =>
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
                "-Variant", variant,
                "-Into", folder.Root,
                "-RunFolder", folder.PathOf("run"),
                "-Seed", Text(RunSeed),
                "-Tick", Text(RunTick),
                "-Width", Text(RunWidth),
                "-Height", Text(RunHeight),
                "-TimeoutSeconds", Text(timeoutSeconds),
            ]);

    private static string Sha256Of(string path)
    {
        using var reading = File.OpenRead(path);
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(reading));
    }

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
