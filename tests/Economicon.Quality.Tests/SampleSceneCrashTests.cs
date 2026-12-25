// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Reports;
using NUnit.Framework;
using SampleScene.Run;

namespace Economicon.Quality.Tests;

/// <summary>
/// A real hosted game that fails on purpose, one kind of thread per run. The sample is the only game in this
/// repo with a window, a renderer and a world behind it, so only here is it seen that a failure on the
/// host's frame thread, on its simulation thread and in a job worker each end the game with a complete
/// report and an engine error's code, and that the start after it offers the player that report and the save
/// from before the crash (goal.md, "The way back").
/// </summary>
/// <remarks>
/// Slow, not fast: a run makes a graphics device and draws before it fails, which no fast test may spend
/// (.claude/rules/tests.md). The picture is small, so what costs time is the device and the processes.
/// </remarks>
[Category("Slow")]
public class SampleSceneCrashTests
{
    /// <summary>The code the guard leaves for the shell: an engine error (design section 9).</summary>
    private const int EngineError = 3;

    private const int Ok = 0;

    /// <summary>What the manifest of a report is called, which only the engine's own tests read by name.</summary>
    private const string Manifest = "crash.json";

    /// <summary>
    /// The fingerprint of no content at all. A run that loaded packs and resolved their defs cannot report
    /// it, so it tells a published fingerprint from a field left at nothing.
    /// </summary>
    private const string NoContentAtAll = "0x0000000000000000";

    /// <summary>A graphics device, a few frames and two ticks; a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(1));

    // SampleScene.Run.dll is beside these tests because the project references the sample, so it is the one
    // the solution build produced in this configuration.
    private static readonly string Sample = Path.Combine(AppContext.BaseDirectory, "SampleScene.Run.dll");

    private string _folder = string.Empty;

    [SetUp]
    public void MakeAFolderForTheRun() =>
        _folder = Directory.CreateTempSubdirectory("economicon-sample-crash-").FullName;

    [TearDown]
    public void RemoveTheFolder() => Directory.Delete(_folder, recursive: true);

    [TestCase(CrashOnPurpose.OnTheFrame, "frame")]
    [TestCase(CrashOnPurpose.InTheSimulation, "simulation")]
    [TestCase(CrashOnPurpose.OnAJobWorker, "job worker")]
    public async Task Run_AskedToFailOnAThread_EndsWithAnEngineErrorAndAReportNamingThatThread(
        string kind, string thread)
    {
        var run = await RunAsync(kind);

        var report = TheOneReport();
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError), run.Output);
            Assert.That(report.GetProperty("thread").GetString(), Is.EqualTo(thread));
            // At least, not exactly: the tick is the one the simulation had reached as the report was
            // written (CrashGuard.Install), and a run failing on the frame thread leaves its simulation
            // advancing until the frame sees the tick it watches for, which on a busy PC is a later one.
            Assert.That(
                report.GetProperty("tick").GetInt64(),
                Is.GreaterThanOrEqualTo(CrashOnPurpose.TickItFailsOn));
            Assert.That(run.StandardError, Does.Not.Contain("Unhandled exception"));
        });
    }

    /// <summary>
    /// What makes the report worth having to whoever reads it: the error with the one inside it that the
    /// sample really raised, the version of the game, the packs it had loaded, the device it was drawing
    /// with and the save it can be sent back to. A real hosted game is the only place all of those come from
    /// a run rather than from a test (goal.md, "It holds the evidence").
    /// </summary>
    [Test]
    public async Task Run_AskedToFail_LeavesAReportHoldingWhatTheRunWasAndWhatItWasDrawingWith()
    {
        var run = await RunAsync(CrashOnPurpose.InTheSimulation);

        var report = TheOneReport();
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError), run.Output);
            Assert.That(
                report.GetProperty("error").GetProperty("inner")[0].GetProperty("message").GetString(),
                Is.EqualTo(CrashOnPurpose.TheErrorOn("simulation thread")));
            Assert.That(
                report.GetProperty("game").GetString(),
                Is.EqualTo(TheCrashGuardOfTheSample.VersionOfThisProgram));
            Assert.That(
                report.GetProperty("packs").EnumerateArray().Select(pack => pack.GetProperty("id").GetString()),
                Does.Contain("sample"));
            Assert.That(
                report.GetProperty("machine").GetProperty("graphicsDevice").GetString(),
                Is.Not.Null,
                "only a host knows the device, and only once it has made one");
            Assert.That(
                ReportedPath.OnThisMachine(report.GetProperty("lastGoodSave").GetString()!),
                Is.EqualTo(TheWayBackItSaved));
            // Exactly here, where the simulation thread is the one that failed: it advances no further, so
            // the tick the report names is the tick the run was on when it broke.
            Assert.That(report.GetProperty("tick").GetInt64(), Is.EqualTo(CrashOnPurpose.TickItFailsOn));
            Assert.That(
                report.GetProperty("contentFingerprint").GetString(),
                Does.Match("^0x[0-9A-F]{16}$").And.Not.EqualTo(NoContentAtAll),
                "the content the run had loaded, as a save and a joining client compare it");
        });
    }

    /// <summary>
    /// The run's own log reaches the report of a hosted game from memory: the sample's log writes to nowhere
    /// at all, so a report holding the lines the run wrote took them from the ring the run gave its guard and
    /// not from a file on disk. It is what the owner is told to open (goal.md, "A folder with the error,
    /// recent log and versions"), so a folder with the manifest alone is not enough.
    /// </summary>
    [Test]
    public async Task Run_AskedToFail_LeavesTheRunsOwnRecentLogBesideTheManifest()
    {
        var run = await RunAsync(CrashOnPurpose.InTheSimulation);

        var folder = TheOneReportFolder();
        var kept = TheOneReport().GetProperty("recentLog");
        var lines = File.ReadAllLines(Path.Combine(folder, kept.GetProperty("file").GetString()!));
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(EngineError), run.Output);
            Assert.That(lines, Has.Some.Contains(SampleSceneRun.ItsPacksAreOpen));
            Assert.That(lines, Has.Some.Contains(SampleSceneRun.ItsSimulationStarted));
        });
    }

    /// <summary>
    /// The fingerprint a report names is of the content that run had loaded: the same sample with its mod
    /// over its base pack crashes with a different one, so whoever reads two reports can tell the content of
    /// the runs apart without the packs beside them (goal.md, "It holds the evidence").
    /// </summary>
    [Test]
    public async Task Run_AskedToFailWithItsModOverItsBasePack_NamesADifferentContentFingerprint()
    {
        var plainly = Path.Combine(_folder, "plain-reports");
        var withTheMod = Path.Combine(_folder, "modded-reports");

        var plain = await RunAsync(CrashOnPurpose.InTheSimulation, plainly, modded: false);
        var modded = await RunAsync(CrashOnPurpose.InTheSimulation, withTheMod, modded: true);

        Assert.Multiple(() =>
        {
            Assert.That(plain.ExitCode, Is.EqualTo(EngineError), plain.Output);
            Assert.That(modded.ExitCode, Is.EqualTo(EngineError), modded.Output);
            Assert.That(
                TheOneReportIn(withTheMod).GetProperty("contentFingerprint").GetString(),
                Is.Not.EqualTo(TheOneReportIn(plainly).GetProperty("contentFingerprint").GetString()));
        });
    }

    /// <summary>
    /// The start after a crash offers the player the report and the save from before it, and writes no
    /// second report of its own: the crashed run left a marker naming the report it wrote.
    /// </summary>
    [Test]
    public async Task Run_StartedAgainAfterItFailed_SaysTheLastRunCrashedAndWhereTheWayBackIs()
    {
        var crashed = await RunAsync(CrashOnPurpose.OnTheFrame);
        var itsReport = TheOneReportFolder();

        var next = await RunAsync(crash: null);

        Assert.Multiple(() =>
        {
            Assert.That(crashed.ExitCode, Is.EqualTo(EngineError), crashed.Output);
            Assert.That(next.ExitCode, Is.EqualTo(Ok), next.Output);
            Assert.That(
                next.StandardOutput,
                Does.Contain(TheCrashGuardOfTheSample.TheLastRunCrashed + itsReport),
                next.StandardOutput);
            Assert.That(
                next.StandardOutput,
                Does.Contain(TheCrashGuardOfTheSample.TheWayBackIs + TheWayBackItSaved),
                next.StandardOutput);
            Assert.That(
                Directory.GetDirectories(TheReportsFolder),
                Is.EqualTo(new[] { itsReport }),
                "the report the crashed run wrote, and no second one made from its marker");
        });
    }

    /// <summary>
    /// A game that asks nothing of the guard runs as it did before crash reports existed: a run with no
    /// reports folder writes the picture it was asked for and says nothing about any run before it.
    /// </summary>
    [Test]
    public async Task Run_WithNoReportsFolderAtAll_DrawsItsSceneAndSaysNothingOfAnyCrash()
    {
        var run = await Command.RunAsync(
            Worktree.Root, RunTimeout, "dotnet", [Sample, "--capture", Path.Combine(_folder, "scene.png")]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(Ok), run.Output);
            Assert.That(File.Exists(Path.Combine(_folder, "scene.png")), Is.True);
            Assert.That(run.StandardOutput, Does.Not.Contain(TheCrashGuardOfTheSample.TheLastRunCrashed));
        });
    }

    /// <summary>
    /// A failure the program answers itself is no crash: a run with a guard still refuses a picture it
    /// cannot write with its own message and code, and leaves no report for it.
    /// </summary>
    [Test]
    public async Task Run_WithAGuardAndAPictureItCannotWrite_RefusesItWithNoReportAtAll()
    {
        var run = await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [Sample, "--capture", _folder, "--reports", TheReportsFolder]);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.Not.EqualTo(EngineError), run.Output);
            Assert.That(run.StandardError, Does.Contain("that path is a folder"));
            Assert.That(Directory.GetDirectories(TheReportsFolder), Is.Empty);
        });
    }

    private string TheReportsFolder => Path.Combine(_folder, "reports");

    private string TheWayBackItSaved => Path.Combine(TheReportsFolder, TheWayBack.FileName);

    private Task<CommandResult> RunAsync(string? crash) =>
        RunAsync(crash, TheReportsFolder, modded: false);

    private Task<CommandResult> RunAsync(string? crash, string reports, bool modded)
    {
        string[] line =
        [
            Sample,
            "--capture", Path.Combine(_folder, "scene.png"),
            "--reports", reports,
            .. modded ? (string[])["--variant", SampleSceneArguments.ModdedVariant] : [],
            .. crash is null ? (string[])[] : ["--crash", crash],
        ];
        return Command.RunAsync(Worktree.Root, RunTimeout, "dotnet", line);
    }

    private string TheOneReportFolder() => TheOneReportFolderIn(TheReportsFolder);

    private static string TheOneReportFolderIn(string reports)
    {
        var folders = Directory.GetDirectories(reports);
        Assert.That(folders, Has.Length.EqualTo(1), "one crash, one report");
        return folders[0];
    }

    private JsonElement TheOneReport() => TheOneReportIn(TheReportsFolder);

    private static JsonElement TheOneReportIn(string reports) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(TheOneReportFolderIn(reports), Manifest)))
            .RootElement;
}
