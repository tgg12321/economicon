// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core.Jobs;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a run says about a tick that failed, and what the world it played says about the same tick: one
/// account, not two (goal.md, <i>Hosts and the CLI agree with the world</i>). The report's error is read off
/// the world's own fault, so whatever faulted the world - a system that threw, or an engine step of the tick
/// - is named the same way in <c>report.json</c> as in the world's read.
/// </summary>
public class RunFaultTests
{
    private const int EngineError = 3;

    private const int FailsAt = 3;

    // The engine's own step that applies a tick's spawns and removals, and the module it belongs to: what a
    // tick that overran the world's entity-ID bound failed in, with no system of a mod's running.
    private const string StructuralChangeStep = "engine:apply-structural-changes";
    private const string EntitiesModule = "engine:entities";

    // Nothing in these scenarios splits its work, so each run is given the one thread that calls it.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 15, 18, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;
    private ScenarioFolder _scenarios = null!;

    [SetUp]
    public void MakeTheFolders()
    {
        _runs = RunsFolder.Create();
        _scenarios = ScenarioFolder.Create();
    }

    [TearDown]
    public void RemoveTheFolders()
    {
        _runs.Dispose();
        _scenarios.Dispose();
    }

    /// <summary>
    /// A system that threw: the report's error and the world's fault name the same tick, the same system,
    /// the same module and the same message, read off the one run that failed.
    /// </summary>
    [Test]
    public void Run_OfAScenarioWhoseSystemThrows_ReportsTheTickSystemAndModuleTheWorldsFaultNames()
    {
        var failed = TheFailedRunOf(
            ScenarioOfTheThrowingModule(), new ModuleCatalog(() => new ThrowingModule(FailsAt)));

        Assert.Multiple(() =>
        {
            Assert.That(failed.ExitCode, Is.EqualTo(EngineError));
            Assert.That(TheErrorIn(failed.Report), Is.EqualTo(failed.Fault));
            Assert.That(
                failed.Fault,
                Is.EqualTo(new FaultRead(
                    FailsAt, ThrowingModule.SystemId, ThrowingModule.Named, ThrowingModule.Said)));
        });
    }

    /// <summary>
    /// An engine step of the tick that failed, with the last system of the tick having finished: the report
    /// names the step and its module, as the world's fault does, and not the system that ran before it.
    /// </summary>
    [Test]
    public void Run_OfAScenarioWhoseTickOverranTheEntityBound_ReportsTheEngineStepTheWorldsFaultNames()
    {
        var failed = TheFailedRunOf(ScenarioOfTheWorkbench(), new ModuleCatalog(() => new OrdersModule()));

        var error = TheErrorIn(failed.Report);
        Assert.Multiple(() =>
        {
            Assert.That(failed.ExitCode, Is.EqualTo(EngineError));
            Assert.That(error, Is.EqualTo(failed.Fault));
            Assert.That((error.Source, error.Module), Is.EqualTo((StructuralChangeStep, EntitiesModule)));
        });
    }

    /// <summary>
    /// The run that keeps a snapshot of a world whose tick failed: the verb finishes and exits 3 rather than
    /// throwing the fault out of itself, keeps no snapshot of a world that cannot be read, and says so in the
    /// report and to whoever ran it (questions.md, A1).
    /// </summary>
    [Test]
    public void Run_WithTheSnapshotOption_OfAScenarioWhoseSystemThrows_ExitsThree_AndKeptNoSnapshot()
    {
        var exitCode = TheVerbOver(
            ScenarioOfTheThrowingModule(), new ModuleCatalog(() => new ThrowingModule(FailsAt)),
            out var output, out _, "--snapshot");

        var snapshot = TheReportIn(_runs.Runs()[0]).GetProperty("snapshot");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(File.Exists(Path.Combine(_runs.Runs()[0], RunFiles.Snapshot)), Is.False);
            Assert.That(snapshot.GetProperty("file").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(snapshot.GetProperty("why").GetString(), Does.Contain(ThrowingModule.SystemId));
            Assert.That(output, Does.Not.Contain(RunFiles.Snapshot));
        });
    }

    /// <summary>
    /// The run that keeps a snapshot of a world every tick of which finished: the report names the file it
    /// kept and has no reason to give for not keeping one.
    /// </summary>
    [Test]
    public void Run_WithTheSnapshotOption_OfAScenarioThatHeld_ReportsTheSnapshotItKept()
    {
        TheVerbOver(ScenarioThatHolds(), ModuleCatalog.OfTheEngine, out _, out _, "--snapshot");

        var snapshot = TheReportIn(_runs.Runs()[0]).GetProperty("snapshot");
        Assert.Multiple(() =>
        {
            Assert.That(snapshot.GetProperty("file").GetString(), Is.EqualTo(RunFiles.Snapshot));
            Assert.That(snapshot.GetProperty("why").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    private static FaultRead TheFaultOf(World world)
    {
        var fault = world.Fault!;
        return new FaultRead(fault.Tick, fault.Source.ToString(), fault.Module.ToString(), fault.ErrorMessage);
    }

    private static FaultRead TheErrorIn(JsonElement report)
    {
        var error = report.GetProperty("errors").EnumerateArray().Single();
        return new FaultRead(
            error.GetProperty("tick").GetInt64(),
            error.GetProperty("system").GetString()!,
            error.GetProperty("module").GetString()!,
            error.GetProperty("message").GetString()!);
    }

    private static JsonElement TheReportIn(string folder) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, RunFiles.Report))).RootElement;

    private static string ScenarioOfTheThrowingModule() =>
        $$"""
        {
          "formatVersion": 2,
          "name": "test:throwing",
          "modules": [{ "id": "{{ThrowingModule.Named}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 6,
          "settings": { "checkpointInterval": 1 }
        }
        """;

    // The mod's workbench places three orders a tick, so its first tick spawns past the one entity ID a
    // scenario that asks for no more is built with: the tick's structural-change step is what fails.
    private static string ScenarioOfTheWorkbench() => ScenarioOf("test:workbench", "testmod:workbench");

    // The engine's own diagnostics load, whose every tick finishes: the run that does keep its snapshot.
    private static string ScenarioThatHolds() => ScenarioOf("test:diag-load", "diag:load");

    private static string ScenarioOf(string name, string module) =>
        $$"""
        {
          "formatVersion": 2,
          "name": "{{name}}",
          "modules": [{ "id": "{{module}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 4
        }
        """;

    private ScenarioRun TheRunOf(string scenarioJson, ModuleCatalog catalog) =>
        ScenarioRun.Start(
            ScenarioFile.ReadFrom(_scenarios.Write(scenarioJson)),
            catalog,
            RunFolder.New(_runs.Path, TimeProvider.System),
            TimeProvider.System,
            new JobScheduler(threadCount: 1),
            writesTrace: false,
            capturesHitches: false);

    // Plays the run until a tick fails, as RunCommand does, and finishes it: the fault is read off the world
    // the run played, and the report once the run has closed the file it wrote.
    private (int ExitCode, FaultRead Fault, JsonElement Report) TheFailedRunOf(
        string scenarioJson, ModuleCatalog catalog)
    {
        int exitCode;
        FaultRead fault;
        string folder;
        using (var run = TheRunOf(scenarioJson, catalog))
        {
            while (run.AdvanceTick())
            {
            }

            exitCode = run.Finish();
            fault = TheFaultOf(run.World);
            folder = run.Folder.Path;
        }

        return (exitCode, fault, TheReportIn(folder));
    }

    private int TheVerbOver(
        string scenarioJson, ModuleCatalog catalog, out string output, out string error, params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", _scenarios.Write(scenarioJson), "--runs", _runs.Path, "--threads", OneThread, .. options],
            written, problems, new FakeClock(Now), catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    // The tick, the step and the module a failure is named by, and what it said: what the report's error and
    // the world's fault read both have to come to.
    private sealed record FaultRead(long Tick, string Source, string Module, string Message);
}
