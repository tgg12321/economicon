// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// CI's capture of the sample scene (<c>.github/sample-capture.ps1</c>), run the way CI runs it. The step
/// exists so every machine the reference pictures are compared on renders the scene at one recorded
/// specification and keeps what it did (work/m4-sample-ci/goal.md), so the ways it could go green having
/// rendered nothing of the kind - a run that could not render, one that timed out, one that wrote no
/// picture, one whose report cannot be read, and one whose picture shows an earlier tick than was asked for -
/// are tested here against a stand-in program rather than left to one CI run to show.
/// </summary>
/// <remarks>
/// Slow, not fast: starting pwsh costs about a second before the sample has drawn anything, which no fast
/// test may spend (.claude/rules/tests.md). The picture is small, so what costs time here is the two
/// processes and not the rendering.
/// </remarks>
[Category("Slow")]
public class SampleCaptureTests
{
    private const int Held = 0;
    private const int Refused = 1;

    private const string BaseVariant = "base";
    private const string ModdedVariant = "modded";

    // The word the NativeAOT job marks its captures with, which is what the published binary's files carry.
    private const string NativeBuild = "aot";

    // Small, and in sizes and a tick none of the sample's defaults would give, so a report that agrees with
    // them is a report of what the helper asked for. The reference captures are 2560x1440; these tests are
    // about the helper, not the picture.
    private const int CaptureSeed = 3;
    private const int CaptureTick = 2;
    private const int CaptureWidth = 320;
    private const int CaptureHeight = 192;

    /// <summary>Two processes, a few drawn frames and a pwsh start; a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(1));

    // SampleScene.Run.dll is beside these tests because the project references the sample, so it is the one
    // the solution build produced in this configuration.
    private static readonly string Sample = Path.Combine(AppContext.BaseDirectory, "SampleScene.Run.dll");

    private static readonly string Script = Path.Combine(Worktree.Root, ".github", "sample-capture.ps1");

    // What the real sample prints for a capture of the base variant at this size, captured once: the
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
                "--seed", CaptureSeed.ToString(CultureInfo.InvariantCulture),
                "--tick", CaptureTick.ToString(CultureInfo.InvariantCulture),
                "--size", $"{CaptureWidth}x{CaptureHeight}",
                "--variant", BaseVariant,
            ]);

        Assert.That(run.ExitCode, Is.EqualTo(Held), run.Output);
        _report = run.StandardOutput;
    }

    [TestCase(SampleCaptureTests.BaseVariant, TestName = "SampleCapture_OfTheBaseVariant_HoldsAndKeepsWhatItDid")]
    [TestCase(SampleCaptureTests.ModdedVariant, TestName = "SampleCapture_OfTheModdedVariant_HoldsAndKeepsWhatItDid")]
    public async Task SampleCapture_OfAVariant_HoldsAndKeepsWhatItDid(string variant)
    {
        using var folder = ScratchFolder.Create();

        var held = await CaptureAsync(folder, variant, "dotnet", Sample);

        var name = ThisMachine.SampleNamed(variant);
        Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
        using var report = JsonDocument.Parse(File.ReadAllText(folder.PathOf($"{name}.json")));
        var scene = report.RootElement;
        Assert.Multiple(() =>
        {
            // The picture, the report the sample wrote beside it, and both streams, each under a name that
            // says which machine and variant they came from.
            Assert.That(new FileInfo(folder.PathOf($"{name}.png")).Length, Is.GreaterThan(0));
            Assert.That(File.ReadAllText(folder.PathOf($"{name}.stdout.txt")), Does.Contain("\"variant\""));
            Assert.That(File.Exists(folder.PathOf($"{name}.stderr.txt")), Is.True);

            Assert.That(scene.GetProperty("variant").GetString(), Is.EqualTo(variant));
            Assert.That(scene.GetProperty("seed").GetInt32(), Is.EqualTo(CaptureSeed));
            Assert.That(scene.GetProperty("width").GetInt32(), Is.EqualTo(CaptureWidth));
            Assert.That(scene.GetProperty("height").GetInt32(), Is.EqualTo(CaptureHeight));
            Assert.That(scene.GetProperty("requestedTick").GetInt64(), Is.EqualTo(CaptureTick));

            // At or past, not equal: the modded variant's rebound key is a command the simulation runs on a
            // later tick, so its picture shows one tick further on than the base variant's.
            Assert.That(scene.GetProperty("publicationTick").GetInt64(), Is.GreaterThanOrEqualTo(CaptureTick));

            // What the log is read for: which backend drew it, and that the scene's own figures are in it.
            Assert.That(held.StandardOutput, Does.Contain(name));
            Assert.That(held.StandardOutput, Does.Contain(scene.GetProperty("gpuBackend").GetString()!));

            // The picture's own fingerprint, so a reference committed from a capture can be shown to be
            // that capture's picture from the log of the run that drew it, without the file itself.
            Assert.That(held.StandardOutput, Does.Contain(Sha256Of(folder.PathOf($"{name}.png"))));
        });
    }

    [Test]
    public async Task SampleCapture_WhenThePictureShowsAnEarlierTickThanRequested_ExitsRed_AndNamesBothTicks()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(
            folder,
            $"\"publicationTick\":{CaptureTick}",
            "\"publicationTick\":1",
            writesAPicture: true,
            exitCode: Held);

        var refused = await CaptureAsync(folder, BaseVariant, "pwsh", standIn);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("tick 1"));
            Assert.That(refused.Output, Does.Contain($"{CaptureTick} asked for"));
        });
    }

    [Test]
    public async Task SampleCapture_WhenNoPictureWasWritten_ExitsRed_AndStillKeepsWhatTheRunPrinted()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, "\"ok\":true", "\"ok\":true", writesAPicture: false, exitCode: Held);

        var refused = await CaptureAsync(folder, BaseVariant, "pwsh", standIn);

        var name = ThisMachine.SampleNamed(BaseVariant);
        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("no picture"));
            Assert.That(File.Exists(folder.PathOf($"{name}.png")), Is.False, "a picture was made up");
            Assert.That(File.ReadAllText(folder.PathOf($"{name}.stdout.txt")), Does.Contain("\"variant\""));
            Assert.That(File.ReadAllText(folder.PathOf($"{name}.stderr.txt")), Does.Contain("stand-in stderr"));
        });
    }

    // The bug this catches is the one that makes a whole run of the check meaningless: a picture left behind
    // by an earlier capture read as this one's, so the comparison passes over a scene nothing drew today.
    [Test]
    public async Task SampleCapture_WhenAnEarlierCapturesPictureIsStillThere_ExitsRed_AndDoesNotReadItAsThisRuns()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, "\"ok\":true", "\"ok\":true", writesAPicture: false, exitCode: Held);
        var name = ThisMachine.SampleNamed(BaseVariant);
        folder.Write($"{name}.png", "a picture an earlier capture left behind");

        var refused = await CaptureAsync(folder, BaseVariant, "pwsh", standIn);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(File.Exists(folder.PathOf($"{name}.png")), Is.False, "the earlier picture was kept");
        });
    }

    [Test]
    public async Task SampleCapture_WhenTheReportCannotBeRead_ExitsRed_AndNamesIt()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(
            folder, _report, "this is not a report", writesAPicture: true, exitCode: Held);

        var refused = await CaptureAsync(folder, BaseVariant, "pwsh", standIn);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("no report"));
        });
    }

    // The sample's own exit codes: this machine cannot render (3), the command line was refused (2) and a
    // run that started and did not finish drawing (1), which is what a resource failure leaves behind.
    [TestCase(3, "cannot render", TestName = "SampleCapture_WhenTheMachineCannotRender_ExitsRed_AndNamesIt")]
    [TestCase(2, "refused the command line", TestName = "SampleCapture_WhenTheCommandLineIsRefused_ExitsRed_AndNamesIt")]
    [TestCase(1, "exited 1", TestName = "SampleCapture_WhenTheRunFailsOverResources_ExitsRed_AndNamesIt")]
    public async Task SampleCapture_WhenTheRunExitsRed_ExitsRed_AndNamesWhy(int exitCode, string says)
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, "\"ok\":true", "\"ok\":true", writesAPicture: false, exitCode: exitCode);

        var refused = await CaptureAsync(folder, BaseVariant, "pwsh", standIn);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain(says));
            Assert.That(
                File.ReadAllText(folder.PathOf($"{ThisMachine.SampleNamed(BaseVariant)}.stderr.txt")),
                Does.Contain("stand-in stderr"),
                "the run's standard error was not kept for the log");
        });
    }

    [Test]
    public async Task SampleCapture_WhenTheRunDoesNotFinishInTime_ExitsRed_AndNamesTheTimeout()
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(
            folder, "\"ok\":true", "\"ok\":true", writesAPicture: true, exitCode: Held, sleepsForSeconds: 60);

        var refused = await CaptureAsync(folder, BaseVariant, "pwsh", standIn, timeoutSeconds: 3);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain("did not finish within 3 seconds"));
        });
    }

    // A report that agrees with itself but not with the command line means the capture is of some other
    // scene than the one the references were taken of, which no pixel comparison downstream would notice.
    [TestCase("\"width\":320", "\"width\":321", "width", TestName = "SampleCapture_WhenTheReportedWidthDiffers_ExitsRed")]
    [TestCase("\"height\":192", "\"height\":193", "height", TestName = "SampleCapture_WhenTheReportedHeightDiffers_ExitsRed")]
    [TestCase("\"seed\":3", "\"seed\":4", "seed", TestName = "SampleCapture_WhenTheReportedSeedDiffers_ExitsRed")]
    [TestCase("\"variant\":\"base\"", "\"variant\":\"modded\"", "variant", TestName = "SampleCapture_WhenTheReportedVariantDiffers_ExitsRed")]
    [TestCase("\"requestedTick\":2", "\"requestedTick\":3", "tick", TestName = "SampleCapture_WhenTheReportedRequestedTickDiffers_ExitsRed")]
    public async Task SampleCapture_WhenTheReportDisagreesWithTheCommandLine_ExitsRed_AndNamesTheField(
        string reported, string insteadOf, string says)
    {
        using var folder = ScratchFolder.Create();
        var standIn = WriteStandIn(folder, reported, insteadOf, writesAPicture: true, exitCode: Held);

        var refused = await CaptureAsync(folder, BaseVariant, "pwsh", standIn);

        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(Refused), refused.Output);
            Assert.That(refused.Output, Does.Contain(says));
        });
    }

    // The native build's capture sits in the same folder as the regular runtime's, so its name has to say
    // which build drew it: two captures under one name would overwrite each other, and the comparison would
    // hold whichever ran last (work/m4-sample-ci/goal.md, "The existing NativeAOT job publishes and runs the
    // sample").
    [Test]
    public async Task SampleCapture_WhenTheBuildIsNamed_CarriesItInEveryFileItLeaves()
    {
        using var folder = ScratchFolder.Create();

        var held = await CaptureAsync(folder, BaseVariant, "dotnet", Sample, build: NativeBuild);

        var name = ThisMachine.SampleNamed(BaseVariant, NativeBuild);
        Assert.That(held.ExitCode, Is.EqualTo(Held), held.Output);
        Assert.Multiple(() =>
        {
            Assert.That(new FileInfo(folder.PathOf($"{name}.png")).Length, Is.GreaterThan(0));
            Assert.That(File.ReadAllText(folder.PathOf($"{name}.stdout.txt")), Does.Contain("\"variant\""));
            Assert.That(File.Exists(folder.PathOf($"{name}.json")), Is.True);
            Assert.That(File.Exists(folder.PathOf($"{name}.stderr.txt")), Is.True);

            // The unmarked name is the regular runtime's, and this capture must not have taken it.
            Assert.That(File.Exists(folder.PathOf($"{ThisMachine.SampleNamed(BaseVariant)}.png")), Is.False);
            Assert.That(held.StandardOutput, Does.Contain(name));
        });
    }

    /// <summary>
    /// A stand-in sample: it prints what the real one printed for this size and variant with one thing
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
        string variant,
        string sample,
        string assembly,
        int timeoutSeconds = 60,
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
                "-Variant", variant,
                "-Into", folder.Root,
                "-Seed", Text(CaptureSeed),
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
