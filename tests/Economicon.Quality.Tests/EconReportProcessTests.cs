// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The built <c>econ</c>, started as a process, reading the reports of real crashed processes: a program
/// crashes on purpose here and another program reads what it left, which is the whole way an agent or the
/// owner goes after a crash (goal.md, "Agents can read them"). What each command prints is tested in-process
/// (<c>ReportCommandTests</c>); only here is it seen on real reports, across two processes, which stream
/// gets what and what the reading process exits with.
/// </summary>
[Category("Slow")]
public class EconReportProcessTests
{
    // Design section 9: 0 ok, 2 usage error, 3 engine error, 4 nothing of that name.
    private const int Ok = 0;

    private const int UsageError = 2;

    private const int EngineError = 3;

    private const int NothingOfThatName = 4;

    private const string Manifest = "crash.json";

    /// <summary>The ticks the crashing program runs before it fails, which its log holds one record of.</summary>
    private const int TickReached = 7;

    /// <summary>A crash and a read of it take about a second each; half a minute means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(30));

    // Both are beside these tests because the project references them, so they are the ones the solution
    // build produced in this configuration. Started through dotnet, as EconProcessTests starts econ.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private static readonly string CrashSmoke =
        Path.Combine(AppContext.BaseDirectory, "Economicon.CrashSmoke.dll");

    private string _reports = string.Empty;

    [SetUp]
    public void MakeAReportsFolder() =>
        _reports = Directory.CreateTempSubdirectory("economicon-econ-report-").FullName;

    [TearDown]
    public void RemoveTheReportsFolder() => Directory.Delete(_reports, recursive: true);

    [Test]
    public async Task ReportList_OfAFolderNoRunHasCrashedIn_IsNoReportsAndNoError()
    {
        var econ = await RunEconAsync("report", "list", "--reports", _reports, "--json");

        using var listed = JsonDocument.Parse(econ.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(Ok));
            Assert.That(econ.StandardError, Is.Empty);
            Assert.That(listed.RootElement.GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(listed.RootElement.GetProperty("shown").GetArrayLength(), Is.Zero);
        });
    }

    [Test]
    public async Task ReportList_AfterTwoRunsCrashed_NamesBothWithTheThreadEachDiedOn()
    {
        await ARunThatCrashesAsync("frame");
        await ARunThatCrashesAsync("simulation");

        var econ = await RunEconAsync("report", "list", "--reports", _reports, "--json");

        using var listed = JsonDocument.Parse(econ.StandardOutput);
        var reports = listed.RootElement.GetProperty("shown");
        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(Ok));
            Assert.That(econ.StandardError, Is.Empty);
            Assert.That(listed.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(ErrorsIn(reports), Has.One.Contains("frame thread").And.One.Contains("simulation thread"));
            Assert.That(
                reports.EnumerateArray().Select(static report => report.GetProperty("uncleanExit").GetBoolean()),
                Has.All.False,
                "both runs caught their own error and reported it");
        });
    }

    [Test]
    public async Task ReportList_AskedForOnePastTheNewest_IsThatOneReportAndTheTotalOfTwo()
    {
        await ARunThatCrashesAsync("frame");
        await ARunThatCrashesAsync("simulation");

        var econ = await RunEconAsync(
            "report", "list", "--reports", _reports, "--limit", "1", "--skip", "1", "--json");

        using var listed = JsonDocument.Parse(econ.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(Ok));
            Assert.That(listed.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(2));
            Assert.That(listed.RootElement.GetProperty("skipped").GetInt32(), Is.EqualTo(1));
            Assert.That(listed.RootElement.GetProperty("shown").GetArrayLength(), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// The whole report of a real crash, read by id: the manifest the crashed process wrote, the records of
    /// the log it kept and the paths of the files beside it.
    /// </summary>
    [Test]
    public async Task ReportRead_ByTheIdOfARealCrashesReport_GivesTheManifestAndTheRunsOwnLogRecords()
    {
        await ARunThatCrashesAsync("simulation");
        var id = Path.GetFileName(TheOneReportFolder());

        var econ = await RunEconAsync("report", "read", id, "--reports", _reports, "--json");

        using var read = JsonDocument.Parse(econ.StandardOutput);
        var manifest = read.RootElement.GetProperty("manifest");
        var log = read.RootElement.GetProperty("recentLog");
        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(Ok));
            Assert.That(econ.StandardError, Is.Empty);
            Assert.That(read.RootElement.GetProperty("finished").GetBoolean(), Is.True);
            Assert.That(manifest.GetProperty("thread").GetString(), Is.EqualTo("simulation"));
            Assert.That(manifest.GetProperty("tick").GetInt64(), Is.EqualTo(TickReached));
            Assert.That(log.GetProperty("records").GetInt32(), Is.EqualTo(TickReached));
            Assert.That(
                TheLastOf(log.GetProperty("shown")).GetProperty("tick").GetInt64(),
                Is.EqualTo(TickReached),
                "the last record of the log is the last tick the run reached");
            Assert.That(
                read.RootElement.GetProperty("artifacts").EnumerateArray()
                    .Select(static file => file.GetProperty("name").GetString()),
                Does.Contain("log.jsonl").And.Not.Contain(Manifest),
                "the manifest is printed; the rest is named by its path");
        });
    }

    /// <summary>
    /// A report carried off somewhere else - sent on, or moved beside the save it names - read by the folder
    /// it is in, with no reports folder named at all.
    /// </summary>
    [Test]
    public async Task ReportRead_ByTheFolderOfAReportMovedElsewhere_ReadsItThere()
    {
        await ARunThatCrashesAsync("frame");
        var moved = Path.Combine(_reports, "the crash I sent on");
        Directory.Move(TheOneReportFolder(), moved);

        var econ = await RunEconAsync("report", "read", moved, "--json");

        using var read = JsonDocument.Parse(econ.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(Ok));
            Assert.That(econ.StandardError, Is.Empty);
            Assert.That(read.RootElement.GetProperty("id").GetString(), Is.EqualTo("the crash I sent on"));
            Assert.That(
                read.RootElement.GetProperty("manifest").GetProperty("thread").GetString(),
                Is.EqualTo("frame"));
        });
    }

    [Test]
    public async Task ReportRead_ByAnIdNoReportHas_SaysSoOnTheErrorOutputAndPrintsNothing()
    {
        var econ = await RunEconAsync(
            "report", "read", "crash-20261201-000000-0a1b2c", "--reports", _reports, "--json");

        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(NothingOfThatName));
            Assert.That(econ.StandardError, Does.Contain("crash-20261201-000000-0a1b2c"));
            Assert.That(econ.StandardOutput, Is.Empty);
        });
    }

    /// <summary>
    /// A report whose manifest was overwritten with something that is no manifest: the file the command line
    /// named is the answer, which is a usage error. The listing still names it, with the reason beside it.
    /// </summary>
    [Test]
    public async Task ReportReadAndList_OfADamagedReport_RefuseTheReadAndStillListIt()
    {
        await ARunThatCrashesAsync("frame");
        var id = Path.GetFileName(TheOneReportFolder());
        await File.WriteAllTextAsync(Path.Combine(TheOneReportFolder(), Manifest), "this is not a manifest");

        var read = await RunEconAsync("report", "read", id, "--reports", _reports, "--json");
        var listed = await RunEconAsync("report", "list", "--reports", _reports, "--json");

        using var listing = JsonDocument.Parse(listed.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(read.ExitCode, Is.EqualTo(UsageError));
            Assert.That(read.StandardError, Does.Contain(Manifest));
            Assert.That(read.StandardOutput, Is.Empty);
            Assert.That(listed.ExitCode, Is.EqualTo(Ok), listed.StandardError);
            Assert.That(listing.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(
                listing.RootElement.GetProperty("shown")[0].GetProperty("problem").GetString(),
                Is.Not.Null.And.Not.Empty);
        });
    }

    /// <summary>
    /// A report of a run that died before it could write its manifest. The manifest is written last and
    /// whole, so a folder without one was never finished: reading it says so and still names the evidence
    /// that did reach the folder, and listing it says the same rather than losing the report beside it.
    /// </summary>
    [Test]
    public async Task ReportRead_OfAReportTheRunNeverFinished_SaysSoAndStillNamesWhatIsThere()
    {
        var halfWritten = Directory.CreateDirectory(
            Path.Combine(_reports, "crash-20261201-000000-0a1b2c")).FullName;
        await File.WriteAllTextAsync(Path.Combine(halfWritten, "log.jsonl"), "{\"tick\":1}\n");

        var econ = await RunEconAsync(
            "report", "read", "crash-20261201-000000-0a1b2c", "--reports", _reports, "--json");

        using var read = JsonDocument.Parse(econ.StandardOutput);
        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(Ok), econ.StandardError);
            Assert.That(read.RootElement.GetProperty("finished").GetBoolean(), Is.False);
            Assert.That(read.RootElement.GetProperty("manifest").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(read.RootElement.GetProperty("problem").GetString(), Does.Contain(Manifest));
            Assert.That(
                read.RootElement.GetProperty("artifacts")[0].GetProperty("name").GetString(),
                Is.EqualTo("log.jsonl"));
        });
    }

    // A folder where the manifest should be: nothing can open it, which is the engine's own error and not
    // the command line's (design section 9).
    [Test]
    public async Task ReportRead_OfAManifestNothingCanOpen_IsAnEngineError()
    {
        var report = Directory.CreateDirectory(
            Path.Combine(_reports, "crash-20261201-000000-0a1b2c")).FullName;
        Directory.CreateDirectory(Path.Combine(report, Manifest));

        var econ = await RunEconAsync(
            "report", "read", "crash-20261201-000000-0a1b2c", "--reports", _reports, "--json");

        Assert.Multiple(() =>
        {
            Assert.That(econ.ExitCode, Is.EqualTo(EngineError));
            Assert.That(econ.StandardError, Is.Not.Empty);
            Assert.That(econ.StandardOutput, Is.Empty);
        });
    }

    private static JsonElement TheLastOf(JsonElement list) => list[list.GetArrayLength() - 1];

    private static string[] ErrorsIn(JsonElement reports) =>
        [.. reports.EnumerateArray().Select(static report => report.GetProperty("error").GetString() ?? "")];

    private string TheOneReportFolder()
    {
        var folders = Directory.GetDirectories(_reports);
        Assert.That(folders, Has.Length.EqualTo(1), "one crash, one report folder");
        return folders[0];
    }

    /// <summary>
    /// A real process that fails on purpose on <paramref name="where"/> and leaves a report behind
    /// (<see cref="Economicon.CrashSmoke.Program"/>, and CrashSmokeTests for what the report holds).
    /// </summary>
    private async Task ARunThatCrashesAsync(string where)
    {
        var crashed = await Command.RunAsync(
            AppContext.BaseDirectory,
            RunTimeout,
            "dotnet",
            CrashSmoke,
            where,
            "--reports",
            _reports,
            "--save",
            Path.Combine(_reports, "before-the-till-jammed.esav"));
        Assert.That(
            crashed.ExitCode,
            Is.EqualTo(Economicon.Reports.CrashGuard.ExitCode),
            $"the run was meant to crash on the {where} thread: {crashed.StandardError}");
    }

    // Started through dotnet, as CI's NativeAOT job starts the JIT build: econ's own launcher looks for a
    // global .NET install, not for the dotnet on the path.
    private static Task<CommandResult> RunEconAsync(params string[] arguments) =>
        Command.RunAsync(AppContext.BaseDirectory, RunTimeout, "dotnet", [Econ, .. arguments]);
}
