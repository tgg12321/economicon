// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Session;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The built <c>econ</c>, started as a process and asked to fail on purpose: only here does a verb that runs
/// a world meet an error nothing in it answers, which is what the crash guard is the backstop for. The report
/// it leaves is read back by another <c>econ</c> process out of the same folder the crashed run was given,
/// so the folder econ writes reports into is one econ reads them from (goal.md, "Agents can read them").
/// </summary>
[Category("Slow")]
public class EconCrashProcessTests
{
    // Design section 9: 0 ok, 2 usage error, 3 engine error - which is what a crash guard leaves
    // (Economicon.Reports.CrashGuard.ExitCode).
    private const int Ok = 0;

    private const int UsageError = 2;

    private const int EngineError = 3;

    /// <summary>A run and a read of its report take about a second each; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    // Beside these tests because the project references Economicon.Cli, so it is the one the solution build
    // produced in this configuration. Started through dotnet, as EconProcessTests starts econ.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    // The engine's own scenario, out of the checkout these tests were built in: a world that is built in a
    // moment and claims nothing, so what ends the run is the failure it was asked for and nothing else.
    private static readonly string DiagLoadScenario = Path.Combine(Worktree.Root, "scenarios", "diag-load.json");

    [Test]
    public async Task Run_AskedToFailOnPurpose_LeavesOneReportBesideItsRuns_AndExitsAsAnEngineError()
    {
        using var folder = ScratchFolder.Create();
        var reportsFolder = folder.PathOf("crash-reports");

        var crashed = await RunEconAsync(
            "run", DiagLoadScenario, "--runs", folder.PathOf("runs"), "--reports", reportsFolder, "--crash");

        var listed = await RunEconAsync("report", "list", "--reports", reportsFolder, "--json");
        using var reports = JsonDocument.Parse(listed.StandardOutput);
        var report = reports.RootElement.GetProperty("shown")[0];
        Assert.Multiple(() =>
        {
            Assert.That(crashed.ExitCode, Is.EqualTo(EngineError), crashed.StandardError);
            Assert.That(reports.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(report.GetProperty("error").GetString(), Does.Contain("fail on purpose"));
            Assert.That(report.GetProperty("problem").GetString(), Is.Null, "the report reads as a whole one");
        });
    }

    [Test]
    public async Task Run_WithACommandLineItRefuses_LeavesNoReportAtAll_AndStillExitsAsAUsageError()
    {
        using var folder = ScratchFolder.Create();
        var reportsFolder = folder.PathOf("crash-reports");

        var refused = await RunEconAsync(
            "run", folder.PathOf("no-such-scenario.json"), "--runs", folder.PathOf("runs"),
            "--reports", reportsFolder);

        var listed = await RunEconAsync("report", "list", "--reports", reportsFolder, "--json");
        using var reports = JsonDocument.Parse(listed.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(refused.ExitCode, Is.EqualTo(UsageError));
            Assert.That(refused.StandardError, Is.Not.Empty);
            Assert.That(listed.ExitCode, Is.EqualTo(Ok));
            Assert.That(reports.RootElement.GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    [Test]
    public async Task Run_ThatEndedProperly_LeavesNoReportBesideItsRuns()
    {
        using var folder = ScratchFolder.Create();
        var reportsFolder = folder.PathOf("crash-reports");

        var ran = await RunEconAsync(
            "run", DiagLoadScenario, "--runs", folder.PathOf("runs"), "--reports", reportsFolder);

        var listed = await RunEconAsync("report", "list", "--reports", reportsFolder, "--json");
        using var reports = JsonDocument.Parse(listed.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(ran.ExitCode, Is.EqualTo(Ok), ran.StandardError);
            Assert.That(reports.RootElement.GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    [Test]
    public async Task Serve_AskedToFailOnPurpose_LeavesAReportHoldingTheFailureAndNoneOfItsClientsToken()
    {
        using var folder = ScratchFolder.Create();
        var runs = folder.PathOf("runs");
        var reportsFolder = folder.PathOf("crash-reports");

        var crashed = await RunEconAsync(
            "serve", DiagLoadScenario, "--runs", runs, "--reports", reportsFolder, "--crash");

        // The serve was failed by an error carrying its own token and never withdrew its connection file,
        // so the token a report must not pass on is one this test can read and look for. Found the way a
        // client finds a served world, which is the only thing in the runs folder that names a token.
        var served = ConnectionFile.NewestServedIn(runs);
        var token = served is null ? null : ConnectionFile.ReadFrom(served)?.Token;
        var report = Directory.GetDirectories(reportsFolder).Single();
        var written = Directory.GetFiles(report, "*", SearchOption.AllDirectories)
            .Select(File.ReadAllText)
            .ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(crashed.ExitCode, Is.EqualTo(EngineError), crashed.StandardError);
            Assert.That(token, Is.Not.Null.And.Not.Empty, "the serve wrote the token it was guarded with");
            Assert.That(written, Has.Some.Contains("fail on purpose"), "the report holds the failure");
            Assert.That(written, Has.None.Contains(token));
        });
    }

    // Started through dotnet, as CI's NativeAOT job starts the JIT build: econ's own launcher looks for a
    // global .NET install, not for the dotnet on the path.
    private static Task<CommandResult> RunEconAsync(params string[] arguments) =>
        Command.RunAsync(AppContext.BaseDirectory, RunTimeout, "dotnet", [Econ, .. arguments]);
}
