// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// CI's capture of the sample screen (<c>.github/sample-screen-capture.ps1</c>), run the way CI runs it. The
/// step exists so every machine whose reference pictures are committed draws each of the goal's size cases
/// at one recorded specification and keeps what it did (work/m5-sample-screen/goal.md, T7), so the ways it
/// could go green having drawn nothing of the kind - a run that could not render, one that timed out, one
/// that wrote no picture, one whose report cannot be read, one whose picture shows another tick or another
/// scale, and one whose screen was not fully drawn - are tested here against a stand-in program rather than
/// left to one CI run to show.
/// </summary>
/// <remarks>
/// Slow, not fast: starting pwsh costs about a second before the sample has drawn anything, which no fast
/// test may spend (.claude/rules/tests.md). The picture is small, so what costs time here is the two
/// processes and not the rendering.
/// </remarks>
[Category("Slow")]
public class SampleScreenCaptureTests
{
    private const int Held = 0;
    private const int Refused = 1;

    /// <summary>The goal's four size cases, as the helper and the reference names write them.</summary>
    private const string FullHd = "fullhd";

    private const string QuadHd = "quadhd";
    private const string UltraHd = "ultrahd";
    private const string PlayerScaled = "playerscaled";
    private const string Modded = "modded";

    // The word the NativeAOT job marks its captures with, which is what the published binary's files carry.
    private const string NativeBuild = "aot";

    // Small, and at a tick none of the sample's defaults would give, so a report that agrees with them is a
    // report of what the helper asked for. The reference captures are drawn at each case's own size at tick
    // 120; these tests are about the helper, not the picture.
    private const int CaptureTick = 3;
    private const int CaptureWidth = 320;
    private const int CaptureHeight = 192;

    /// <summary>Two processes, a few drawn frames and a pwsh start; two minutes means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(2));

    // SampleScreen.Run.dll is beside these tests because the project references the sample, so it is the one
    // the solution build produced in this configuration.
    private static readonly string Sample = Path.Combine(AppContext.BaseDirectory, "SampleScreen.Run.dll");

    private static readonly string Script =
        Path.Combine(Worktree.Root, ".github", "sample-screen-capture.ps1");

    // What the real sample prints for a capture of the full-HD case at this size, captured once: the
    // stand-in cases below start from it and change one thing, so no case can pass over a report shape the
    // sample never writes.
    private string _report = string.Empty;

    [OneTimeSetUp]
    public async Task CaptureWhatTheRealSampleReports()
    {
        using var folder = ScratchFolder.Create();
        var run = await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [
                Sample,
                "--capture", folder.PathOf("report-source.png"),
                "--tick", Text(CaptureTick),
                "--size", $"{CaptureWidth}x{CaptureHeight}",
                "--display-scale", "1",
                "--player-scale", "100",
            ]);

        Assert.That(run.ExitCode, Is.EqualTo(Held), run.Output);
        _report = run.StandardOutput;
    }

    [TestCase(SampleScreenCaptureTests.FullHd, "1/1", "base", TestName = "SampleScreenCapture_OfTheFullHdCase_HoldsAndKeepsWhatItDid")]
    [TestCase(SampleScreenCaptureTests.QuadHd, "4/3", "base", TestName = "SampleScreenCapture_OfTheQuadHdCase_HoldsAndKeepsWhatItDid")]
    [TestCase(SampleScreenCaptureTests.UltraHd, "2/1", "base", TestName = "SampleScreenCapture_OfTheUltraHdCase_HoldsAndKeepsWhatItDid")]
    [TestCase(SampleScreenCaptureTests.PlayerScaled, "5/4", "base", TestName = "SampleScreenCapture_OfThePlayerScaledCase_HoldsAndKeepsWhatItDid")]
    [TestCase(SampleScreenCaptureTests.Modded, "1/1", "modded", TestName = "SampleScreenCapture_OfTheModdedCase_HoldsAndKeepsWhatItDid")]
    public async Task SampleScreenCapture_OfACase_HoldsAndKeepsWhatItDid(string sizeCase, string scale, string variant)
    {
        using var folder = ScratchFolder.Create();

        var held = await CaptureAsync(folder, sizeCase, "dotnet", Sample);

        var name = ScreenNamed(sizeCase);
        Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
        using var report = JsonDocument.Parse(File.ReadAllText(folder.PathOf($"{name}.json")));
        var screen = report.RootElement;
        Assert.Multiple(() =>
        {
            // The picture, the report the sample wrote beside it, and both streams, each under a name that
            // says which machine and case they came from.
            Assert.That(new FileInfo(folder.PathOf($"{name}.png")).Length, Is.GreaterThan(0));
            Assert.That(File.ReadAllText(folder.PathOf($"{name}.stdout.txt")), Does.Contain("\"scale\""));
            Assert.That(File.Exists(folder.PathOf($"{name}.stderr.txt")), Is.True);

            // The scale is what one case differs from another by, and the two sizes that share a picture
            // size - full HD and the player-scaled reflow - differ by nothing else.
            Assert.That(screen.GetProperty("scale").GetString(), Is.EqualTo(scale));

            // And the packs: the modded case is drawn at the full-HD specification, so the mod being loaded
            // is the whole difference between its picture and the full-HD one.
            Assert.That(screen.GetProperty("variant").GetString(), Is.EqualTo(variant));
            Assert.That(screen.GetProperty("width").GetInt32(), Is.EqualTo(CaptureWidth));
            Assert.That(screen.GetProperty("height").GetInt32(), Is.EqualTo(CaptureHeight));
            Assert.That(screen.GetProperty("requestedTick").GetInt64(), Is.EqualTo(CaptureTick));

            // Exactly the tick: the run holds its simulation there, which is what makes the picture the
            // same on every run of the same backend.
            Assert.That(screen.GetProperty("publicationTick").GetInt64(), Is.EqualTo(CaptureTick));

            // What the log is read for: which backend drew it, and the screen's own words in the picture.
            Assert.That(held.StandardOutput, Does.Contain(name));
            Assert.That(held.StandardOutput, Does.Contain(screen.GetProperty("gpuBackend").GetString()!));

            // The picture's own fingerprint, so a reference committed from a capture can be shown to be
            // that capture's picture from the log of the run that drew it, without the file itself.
            Assert.That(held.StandardOutput, Does.Contain(Sha256Of(folder.PathOf($"{name}.png"))));
        });
    }

    // The scales are the case's own and no argument moves them: a step that could ask for another scale
    // could capture the full-HD picture and have it compared with the player-scaled reference.
    [Test]
    public async Task SampleScreenCapture_GivenAScaleOfItsOwn_RefusesTheArgument()
    {
        using var folder = ScratchFolder.Create();

        var refused = await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "pwsh",
            [
                "-NoProfile", "-File", Script,
                "-Sample", "dotnet", "-Assembly", Sample,
                "-Case", FullHd, "-Into", folder.Root,
                "-PlayerScale", "125",
            ]);

        Assert.That(refused.ExitCode, Is.Not.EqualTo(Held), refused.Output);
    }

    [Test]
    public async Task SampleScreenCapture_WhenThePictureShowsAnotherTickThanRequested_ExitsRed_AndNamesBothTicks()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(
            folder,
            $"\"publicationTick\":{CaptureTick}",
            "\"publicationTick\":9",
            writesAPicture: true,
            exitCode: Held);

        var refused = await CaptureAsync(folder, FullHd, "pwsh", standIn);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("tick 9"));
            Assert.That(refused.Output, Does.Contain($"{CaptureTick} it was held at"));
        });
    }

    // A screen whose glyphs never reached the picture is every box of the interface and none of its words.
    // A reference committed from such a run would hold every later run to a wordless screen.
    [TestCase("\"glyphsPending\":0", "\"glyphsPending\":4", TestName = "SampleScreenCapture_WhenGlyphsWereStillWaitedFor_ExitsRed")]
    [TestCase("\"pagesWaitingForTheGpu\":0", "\"pagesWaitingForTheGpu\":1", TestName = "SampleScreenCapture_WhenAnAtlasPageNeverReachedTheGpu_ExitsRed")]
    public async Task SampleScreenCapture_WhenTheScreenWasNotFullyDrawn_ExitsRed_AndNamesIt(
        string reported, string insteadOf)
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, reported, insteadOf, writesAPicture: true, exitCode: Held);

        var refused = await CaptureAsync(folder, FullHd, "pwsh", standIn);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("not fully drawn"));
        });
    }

    [Test]
    public async Task SampleScreenCapture_WhenNoPictureWasWritten_ExitsRed_AndStillKeepsWhatTheRunPrinted()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, "\"ok\":true", "\"ok\":true", writesAPicture: false, exitCode: Held);

        var refused = await CaptureAsync(folder, FullHd, "pwsh", standIn);

        var name = ScreenNamed(FullHd);
        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("no picture"));
            Assert.That(File.Exists(folder.PathOf($"{name}.png")), Is.False, "a picture was made up");
            Assert.That(File.ReadAllText(folder.PathOf($"{name}.stdout.txt")), Does.Contain("\"scale\""));
            Assert.That(File.ReadAllText(folder.PathOf($"{name}.stderr.txt")), Does.Contain("stand-in stderr"));
        });
    }

    // The bug this catches is the one that makes a whole run of the check meaningless: a picture left behind
    // by an earlier capture read as this one's, so the comparison passes over a screen nothing drew today.
    [Test]
    public async Task SampleScreenCapture_WhenAnEarlierCapturesPictureIsStillThere_ExitsRed_AndDoesNotReadItAsThisRuns()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, "\"ok\":true", "\"ok\":true", writesAPicture: false, exitCode: Held);
        var name = ScreenNamed(FullHd);
        folder.Write($"{name}.png", "a picture an earlier capture left behind");

        var refused = await CaptureAsync(folder, FullHd, "pwsh", standIn);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(File.Exists(folder.PathOf($"{name}.png")), Is.False, "the earlier picture was kept");
        });
    }

    [Test]
    public async Task SampleScreenCapture_WhenTheReportCannotBeRead_ExitsRed_AndNamesIt()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(
            folder, _report, "this is not a report", writesAPicture: true, exitCode: Held);

        var refused = await CaptureAsync(folder, FullHd, "pwsh", standIn);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("no report"));
        });
    }

    // The sample's own exit codes: this machine cannot render (3), the command line was refused (2) and a
    // run that started and did not finish drawing (1), which is what a resource failure leaves behind.
    [TestCase(3, "cannot render", TestName = "SampleScreenCapture_WhenTheMachineCannotRender_ExitsRed_AndNamesIt")]
    [TestCase(2, "refused the command line", TestName = "SampleScreenCapture_WhenTheCommandLineIsRefused_ExitsRed_AndNamesIt")]
    [TestCase(1, "exited 1", TestName = "SampleScreenCapture_WhenTheRunFailsOverResources_ExitsRed_AndNamesIt")]
    public async Task SampleScreenCapture_WhenTheRunExitsRed_ExitsRed_AndNamesWhy(int exitCode, string says)
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, "\"ok\":true", "\"ok\":true", writesAPicture: false, exitCode: exitCode);

        var refused = await CaptureAsync(folder, FullHd, "pwsh", standIn);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain(says));
            Assert.That(
                File.ReadAllText(folder.PathOf($"{ScreenNamed(FullHd)}.stderr.txt")),
                Does.Contain("stand-in stderr"),
                "the run's standard error was not kept for the log");
        });
    }

    [Test]
    public async Task SampleScreenCapture_WhenTheRunDoesNotFinishInTime_ExitsRed_AndNamesTheTimeout()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(
            folder, "\"ok\":true", "\"ok\":true", writesAPicture: true, exitCode: Held, sleepsForSeconds: 60);

        var refused = await CaptureAsync(folder, FullHd, "pwsh", standIn, timeoutSeconds: 3);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("did not finish within 3 seconds"));
        });
    }

    // A report that agrees with itself but not with the command line means the capture is of some other
    // screen than the one the references were taken of, which no pixel comparison downstream would notice.
    [TestCase("\"width\":320", "\"width\":321", "width", TestName = "SampleScreenCapture_WhenTheReportedWidthDiffers_ExitsRed")]
    [TestCase("\"height\":192", "\"height\":193", "height", TestName = "SampleScreenCapture_WhenTheReportedHeightDiffers_ExitsRed")]
    [TestCase("\"scale\":\"1/1\"", "\"scale\":\"5/4\"", "scale", TestName = "SampleScreenCapture_WhenTheReportedScaleDiffers_ExitsRed")]
    [TestCase("\"requestedTick\":3", "\"requestedTick\":4", "tick", TestName = "SampleScreenCapture_WhenTheReportedRequestedTickDiffers_ExitsRed")]
    [TestCase("\"variant\":\"base\"", "\"variant\":\"modded\"", "variant", TestName = "SampleScreenCapture_WhenTheReportedVariantDiffers_ExitsRed")]
    public async Task SampleScreenCapture_WhenTheReportDisagreesWithTheCommandLine_ExitsRed_AndNamesTheField(
        string reported, string insteadOf, string says)
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, reported, insteadOf, writesAPicture: true, exitCode: Held);

        var refused = await CaptureAsync(folder, FullHd, "pwsh", standIn);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain(says));
        });
    }

    // The native build's capture sits in the same folder as the regular runtime's, so its name has to say
    // which build drew it: two captures under one name would overwrite each other, and the comparison would
    // hold whichever ran last.
    [Test]
    public async Task SampleScreenCapture_WhenTheBuildIsNamed_CarriesItInEveryFileItLeaves()
    {
        using var folder = ScratchFolder.Create();

        var held = await CaptureAsync(folder, FullHd, "dotnet", Sample, build: NativeBuild);

        var name = $"screen-{ThisMachine.Trail}-{NativeBuild}-{FullHd}";
        Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
        Assert.Multiple(() =>
        {
            Assert.That(new FileInfo(folder.PathOf($"{name}.png")).Length, Is.GreaterThan(0));
            Assert.That(File.ReadAllText(folder.PathOf($"{name}.stdout.txt")), Does.Contain("\"scale\""));
            Assert.That(File.Exists(folder.PathOf($"{name}.json")), Is.True);
            Assert.That(File.Exists(folder.PathOf($"{name}.stderr.txt")), Is.True);

            // The unmarked name is the regular runtime's, and this capture must not have taken it.
            Assert.That(File.Exists(folder.PathOf($"{ScreenNamed(FullHd)}.png")), Is.False);
            Assert.That(held.StandardOutput, Does.Contain(name));
        });
    }

    /// <summary>What this machine's capture or reference of one size case is called.</summary>
    internal static string ScreenNamed(string sizeCase) => $"screen-{ThisMachine.Trail}-{sizeCase}";

    /// <summary>
    /// A stand-in sample: it prints what the real one printed for this size and case with one thing
    /// replaced, writes a picture or does not, waits, and exits with the code given. Nothing but the report,
    /// the picture's existence and the exit code is pretended.
    /// </summary>
    private string WriteStandIn(
        ScratchFolder folder,
        string reported,
        string insteadOf,
        bool writesAPicture,
        int exitCode,
        int sleepsForSeconds = 0)
    {
        folder.Write("stand-in-report.json", _report.Replace(reported, insteadOf, StringComparison.Ordinal));

        return folder.Write(
            "stand-in-sample.ps1",
            """
            $capture = $args[[Array]::IndexOf($args, '--capture') + 1]
            Start-Sleep -Seconds SLEEP
            if (PICTURE) { Set-Content -LiteralPath $capture -Value 'a stand-in wrote this' -NoNewline }
            Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'stand-in-report.json')
            [Console]::Error.WriteLine('stand-in stderr')
            exit EXIT
            """
                .Replace("SLEEP", Text(sleepsForSeconds), StringComparison.Ordinal)
                .Replace("PICTURE", writesAPicture ? "$true" : "$false", StringComparison.Ordinal)
                .Replace("EXIT", Text(exitCode), StringComparison.Ordinal));
    }

    private static Task<CommandResult> CaptureAsync(
        ScratchFolder folder,
        string sizeCase,
        string sample,
        string assembly,
        int timeoutSeconds = 120,
        string build = "") =>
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
                "-Case", sizeCase,
                "-Into", folder.Root,
                "-Tick", Text(CaptureTick),
                "-Width", Text(CaptureWidth),
                "-Height", Text(CaptureHeight),
                "-TimeoutSeconds", Text(timeoutSeconds),
                .. build.Length > 0 ? new[] { "-Build", build } : [],
            ]);

    private static string Sha256Of(string path)
    {
        using var reading = File.OpenRead(path);
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(reading));
    }

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
