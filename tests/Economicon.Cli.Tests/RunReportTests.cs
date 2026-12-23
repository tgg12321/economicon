// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What one run of <c>econ run</c> leaves behind: a folder of its own holding <c>report.json</c>,
/// <c>log.jsonl</c> and the trace it was asked for (design section 9). The report says what ran, whether it
/// passed, where the ticks went, what the metrics came to, the hash of the state at each checkpoint, and any
/// engine error, so an agent reads a run instead of watching one.
/// </summary>
public class RunReportTests
{
    private const int Ok = 0;
    private const int UsageError = 2;
    private const int EngineError = 3;

    private const int Ticks = 5;

    // No scenario in these tests splits its work, so each run is given the one thread that calls it rather
    // than a pool of the machine's cores: a fixture of these runs would otherwise start one such pool per
    // test, and the whole fast suite would be contending for threads nothing uses.
    private const string OneThread = "1";


    // Five ticks of the engine's diagnostics load, whose systems log lines and record metrics every tick,
    // with the hash trail taking every other tick so the last tick is not a checkpoint.
    private const string DiagLoad = """
        {
          "formatVersion": 2,
          "name": "test:diag-load",
          "modules": [{ "id": "diag:load", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 5,
          "settings": { "checkpointInterval": 2 }
        }
        """;

    // The same load with no settings at all, so the run is made with the engine's own numbers.
    private const string DiagLoadWithNoSettings = """
        {
          "formatVersion": 2,
          "name": "test:diag-load",
          "modules": [{ "id": "diag:load", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 5
        }
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    // The files a passing run leaves, in ordinal order of their names. Every world of a run is played
    // inside a session, so every run records its commands, whether any were given or not.
    private static readonly string[] TheReportTheLogAndTheCommands =
        ["commands.ecmd", "log.jsonl", "replay.erpl", "report.json"];

    // The files a run that failed and was asked for a trace leaves, in ordinal order of their names: a run
    // that failed bundles its first failure as well (work/m2-invariants-bundles, T8).
    private static readonly string[] TheFilesOfARunThatBrokeWithATrace =
        ["commands.ecmd", "failure.ebun", "log.jsonl", "replay.erpl", "report.json", "trace.json"];

    // The engine's diagnostics load: ten systems, each a hundredth of the load (DiagModule).
    private static readonly string[] DiagLoadModule = ["diag:load 1.0.0"];

    // The load's ten systems and the engine's own command step, which every world runs first.
    private const int DiagLoadSystemCount = DiagWorld.Systems + 1;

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

    [Test]
    public void Run_OfAScenarioThatPasses_LeavesAFolderOfItsOwnHoldingTheReportTheLogAndTheCommands()
    {
        var exitCode = RunScenario(DiagLoad, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(_runs.Runs(), Has.Length.EqualTo(1));
            Assert.That(FilesOfTheRun(), Is.EqualTo(TheReportTheLogAndTheCommands));
            Assert.That(output, Does.Contain(Path.GetFileName(_runs.Runs()[0])));
        });
    }

    // Two runs may not share a folder, whatever the clock says: a run never writes over what another left.
    [Test]
    public void Run_TwiceUnderOneClockThatStandsStill_LeavesAFolderForEachRun()
    {
        var path = _scenarios.Write(DiagLoad);
        var clock = new StandingClock();

        var first = RunTheVerb(path, clock, out _, out _);
        var second = RunTheVerb(path, clock, out _, out _);

        Assert.That((first, second), Is.EqualTo((Ok, Ok)));
        Assert.That(_runs.Runs(), Has.Length.EqualTo(2));
    }

    [Test]
    public void Report_OfARunThatPassed_SaysItsFormatTheEngineAndTheScenarioWithItsModulesAndSettings()
    {
        RunScenario(DiagLoad, out _, out _);

        var report = TheReport();

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("formatVersion").GetInt32(), Is.EqualTo(1));
            Assert.That(report.GetProperty("engine").GetProperty("name").GetString(), Is.EqualTo("Economicon"));
            Assert.That(report.GetProperty("engine").GetProperty("contractVersion").GetInt32(), Is.Zero);
            Assert.That(report.GetProperty("scenario").GetProperty("name").GetString(), Is.EqualTo("test:diag-load"));
            Assert.That(report.GetProperty("scenario").GetProperty("seed").GetUInt64(), Is.EqualTo(7));
            Assert.That(report.GetProperty("scenario").GetProperty("ticks").GetInt32(), Is.EqualTo(Ticks));
            Assert.That(
                report.GetProperty("scenario").GetProperty("settings").GetProperty("checkpointInterval").GetInt32(),
                Is.EqualTo(2));
            Assert.That(TheModules(report), Is.EqualTo(DiagLoadModule));
            Assert.That(report.GetProperty("pass").GetBoolean(), Is.True);
        });
    }

    // Where the run went: the whole tick, and every system with the module that brought it, so a report says
    // which module - the engine's or a mod's - spent the tick.
    [Test]
    public void Report_OfARunThatPassed_TimesTheWholeTickAndEverySystemByItsModule()
    {
        RunScenario(DiagLoad, out _, out _);

        var report = TheReport();
        var systems = report.GetProperty("systems").EnumerateArray().ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("tickTimes").GetProperty("ticks").GetInt64(), Is.EqualTo(Ticks));
            Assert.That(TheThreeTimes(report.GetProperty("tickTimes")), Has.All.GreaterThanOrEqualTo(0));
            Assert.That(systems, Has.Length.EqualTo(DiagLoadSystemCount));
            Assert.That(
                Reported(systems[0]),
                Is.EqualTo((DiagWorld.CommandStep, "engine:commands", nameof(SystemPhase.ApplyCommands))));
            Assert.That(
                Reported(systems[1]), Is.EqualTo(("diag:system0", "diag:load", nameof(SystemPhase.Update))));
            Assert.That(
                systems.Skip(1).Select(system => system.GetProperty("module").GetString()),
                Has.All.EqualTo("diag:load"));
            Assert.That(
                systems.Skip(1).Select(system => system.GetProperty("phase").GetString()),
                Has.All.EqualTo(nameof(SystemPhase.Update)));
            Assert.That(TheThreeTimes(systems[1]), Has.All.GreaterThanOrEqualTo(0));
        });
    }

    [Test]
    public void Report_OfARunThatPassed_SummarisesEveryMetricSeriesTheModulesRegistered()
    {
        RunScenario(DiagLoad, out _, out _);

        var metrics = TheReport().GetProperty("metrics").EnumerateArray().ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(metrics, Is.Not.Empty);
            var names = metrics.Select(series => series.GetProperty("name").GetString()!).ToArray();
            Assert.That(
                names,
                Is.EqualTo(names.Order(StringComparer.Ordinal)),
                "ordinal order of the names: the same order on every run, machine and culture");
            foreach (var series in metrics)
            {
                Assert.That(series.GetProperty("least").GetInt64(), Is.LessThanOrEqualTo(series.GetProperty("greatest").GetInt64()));
                Assert.That(series.GetProperty("last").GetInt64(), Is.InRange(
                    series.GetProperty("least").GetInt64(), series.GetProperty("greatest").GetInt64()));
            }
        });
    }

    // The trail is every checkpoint tick and the last tick, whether or not the interval reaches it: with an
    // interval of two over five ticks, ticks 0, 2 and 4 are checkpoints and 4 is also the last.
    [Test]
    public void Report_OfARunThatPassed_HoldsTheWorldsHashAtEveryCheckpointAndAtTheLastTick()
    {
        RunScenario(DiagLoad, out _, out _);

        var trail = TheReport().GetProperty("hashTrail").EnumerateArray().ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(trail.Select(entry => entry.GetProperty("tick").GetInt64()), Is.EqualTo(new long[] { 0, 2, 4 }));
            Assert.That(
                trail.Select(entry => entry.GetProperty("hash").GetString()!),
                Has.All.Length.EqualTo(16),
                "a hash is the sixteen hexadecimal digits the hash trail file writes");
        });
    }

    /// <summary>
    /// The numbers a scenario that says nothing about them is run with, which the report says were in force
    /// (docs/formats/report-file.md) and the scenario format documents as the engine's own: a 13.9 ms hitch
    /// budget (design section 9's hitch line), a checkpoint every 100 ticks and a 20-entry page. They are
    /// written out here rather than read from the engine's constants, so changing one of them without
    /// changing what is documented makes this red.
    /// </summary>
    [Test]
    public void Report_OfAScenarioThatSetNoSettings_SaysTheRunWasMadeWithTheDocumentedDefaults()
    {
        RunScenario(DiagLoadWithNoSettings, out _, out _);

        var settings = TheReport().GetProperty("scenario").GetProperty("settings");

        Assert.Multiple(() =>
        {
            Assert.That(settings.GetProperty("hitchBudgetMicroseconds").GetInt32(), Is.EqualTo(13_900));
            Assert.That(settings.GetProperty("checkpointInterval").GetInt32(), Is.EqualTo(100));
            Assert.That(settings.GetProperty("pageSize").GetInt32(), Is.EqualTo(20));
        });
    }

    // An interval that does not reach the last tick: of five ticks with an interval of three, ticks 0 and 3
    // are checkpoints and the last tick 4 is neither, so only the last-tick entry puts it in the trail.
    [Test]
    public void Report_OfARunWhoseLastTickIsNoCheckpoint_HoldsThatTicksHashAllTheSame()
    {
        RunScenario(ScenarioOfTicks(5, checkpointInterval: 3), out _, out _);

        var trail = TheReport().GetProperty("hashTrail").EnumerateArray().ToArray();

        Assert.That(trail.Select(entry => entry.GetProperty("tick").GetInt64()), Is.EqualTo(new long[] { 0, 3, 4 }));
    }

    [Test]
    public void Log_OfARunThatPassed_CarriesTheTickAndTheSystemOfEveryLineWrittenInATick()
    {
        RunScenario(DiagLoad, out _, out _);

        var lines = TheLogLines();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Is.Not.Empty);
            foreach (var line in lines)
            {
                Assert.That(line.GetProperty("tick").GetInt64(), Is.InRange(0, Ticks - 1));
                Assert.That(line.GetProperty("system").GetString(), Does.StartWith("diag:"));
            }
        });
    }

    [Test]
    public void Run_WithoutBeingAskedForATrace_WritesNone()
    {
        RunScenario(DiagLoad, out _, out _);

        Assert.Multiple(() =>
        {
            Assert.That(FilesOfTheRun(), Does.Not.Contain("trace.json"));
            Assert.That(TheReport().GetProperty("run").GetProperty("trace").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    [Test]
    public void Run_AskedForATrace_WritesOneHoldingTheZonesTheTicksOpened()
    {
        var exitCode = RunScenario(DiagLoad, out _, out var error, "--trace");

        var trace = TheRunsFile("trace.json");

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(TheReport().GetProperty("run").GetProperty("trace").GetString(), Is.EqualTo("trace.json"));
            Assert.That(trace.GetProperty("traceEvents").GetArrayLength(), Is.GreaterThan(0));
        });
    }

    /// <summary>
    /// The equality every later child rests on: two runs of one scenario leave the same log, byte for byte,
    /// and the same report but for the fields the format says may differ - the times, the run's ID and its
    /// paths (docs/formats/report-file.md).
    /// </summary>
    [Test]
    public void Run_TwiceOfOneScenario_LeavesTheSameLogBytesAndTheSameReportButForWhatMayDiffer()
    {
        var path = _scenarios.Write(DiagLoad);

        RunTheVerb(path, TimeProvider.System, out _, out _);
        RunTheVerb(path, TimeProvider.System, out _, out _);
        var folders = _runs.Runs();

        Assert.Multiple(() =>
        {
            Assert.That(
                File.ReadAllBytes(Path.Combine(folders[0], "log.jsonl")),
                Is.EqualTo(File.ReadAllBytes(Path.Combine(folders[1], "log.jsonl"))));
            Assert.That(WhatMayNotDiffer(ReportIn(folders[0])), Is.EqualTo(WhatMayNotDiffer(ReportIn(folders[1]))));
        });
    }

    /// <summary>
    /// A system that throws is an engine error: exit 3, the report written and saying fail, naming the tick,
    /// the system, its module and what the exception said, and the lines the failed tick wrote in the log.
    /// </summary>
    [Test]
    public void Run_OfAModuleWhoseSystemThrows_ExitsThree_WithTheReportNamingTheTickTheSystemAndItsModule()
    {
        const int FailsAt = 3;
        var path = _scenarios.Write(ScenarioOfTheThrowingModule());
        var catalog = new ModuleCatalog(() => new ThrowingModule(FailsAt));

        var exitCode = RunTheVerb(path, new FakeClock(Now), catalog, out var output, out _);

        var report = TheReport();
        var errors = report.GetProperty("errors").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(report.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(errors, Has.Length.EqualTo(1));
            Assert.That(errors[0].GetProperty("tick").GetInt64(), Is.EqualTo(FailsAt));
            Assert.That(errors[0].GetProperty("system").GetString(), Is.EqualTo(ThrowingModule.SystemId));
            Assert.That(errors[0].GetProperty("module").GetString(), Is.EqualTo(ThrowingModule.Named));
            Assert.That(errors[0].GetProperty("message").GetString(), Is.EqualTo(ThrowingModule.Said));
            Assert.That(output, Does.Contain(ThrowingModule.Said));
        });
    }

    /// <summary>
    /// A run that broke still leaves files a tool can read: the report closed as complete JSON and every
    /// line of the log complete JSON of its own. Nothing is half-written, however the run ended.
    /// </summary>
    [Test]
    public void Run_OfAModuleWhoseSystemThrows_LeavesEveryFileOfTheRunFolderCompleteJson()
    {
        var path = _scenarios.Write(ScenarioOfTheThrowingModule());

        RunTheVerb(path, new FakeClock(Now), CatalogOfTheThrowingModule(), out _, out _, "--trace");

        Assert.Multiple(() =>
        {
            Assert.That(FilesOfTheRun(), Is.EqualTo(TheFilesOfARunThatBrokeWithATrace));
            Assert.That(() => TheRunsFile("report.json"), Throws.Nothing);
            Assert.That(() => TheRunsFile("trace.json"), Throws.Nothing);
            Assert.That(() => TheLogLines(), Throws.Nothing);
        });
    }

    /// <summary>
    /// The log is flushed when a run breaks, so every line written before the error is in the file - the
    /// failed tick's own line included, which is the one that says what the system was doing when it threw.
    /// </summary>
    [Test]
    public void Run_OfAModuleWhoseSystemThrows_HoldsEveryLineWrittenBeforeTheErrorIncludingTheFailedTicks()
    {
        const int FailsAt = 3;
        var path = _scenarios.Write(ScenarioOfTheThrowingModule());

        RunTheVerb(path, new FakeClock(Now), new ModuleCatalog(() => new ThrowingModule(FailsAt)), out _, out _);

        var ticksLogged = TheLogLines()
            .Where(line => string.Equals(line.GetProperty("system").GetString(), ThrowingModule.SystemId, StringComparison.Ordinal))
            .Select(line => line.GetProperty("tick").GetInt64())
            .ToArray();
        Assert.That(ticksLogged, Is.EqualTo(Enumerable.Range(0, FailsAt + 1).Select(tick => (long)tick)));
    }

    // Only the ticks that ran are timed, and the hash trail stops where the run stopped.
    [Test]
    public void Run_OfAModuleWhoseSystemThrows_TimesTheTicksThatRanAndNoMore()
    {
        var path = _scenarios.Write(ScenarioOfTheThrowingModule());

        RunTheVerb(path, new FakeClock(Now), new ModuleCatalog(() => new ThrowingModule(failsAt: 3)), out _, out _);

        Assert.That(TheReport().GetProperty("tickTimes").GetProperty("ticks").GetInt64(), Is.EqualTo(3));
    }

    // A world the scenario's modules cannot build never had a report: the message says why, and nothing ran.
    [Test]
    public void Run_OfAModuleWhoseDependencyIsMissing_ExitsTwo_AndLeavesNoReport()
    {
        var path = _scenarios.Write(ScenarioOfTicks(2, checkpointInterval: 1, modules: """
            { "id": "testmod:mod", "version": "2.1.0" }
            """));

        var exitCode = RunTheVerb(
            path, new FakeClock(Now), new ModuleCatalog(() => new TestMod.WorkshopModule()), out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("diag:load"));
            Assert.That(FilesOfTheRun(), Does.Not.Contain("report.json"));
        });
    }

    /// <summary>
    /// The stores of decimal numbers a run's world holds are read off its report, by <c>pack:name</c>, in
    /// the order the world holds them: a reader of the report knows the run's results hold on the machine
    /// and build that ran it alone (design section 5), without opening the world. A table store of a
    /// decimal column and a component of a decimal field are both in the list.
    /// </summary>
    [Test]
    public void Report_OfARunOfAWorldOfDecimalStores_NamesEveryStoreThatHoldsThem_InTheWorldsOrder()
    {
        var path = _scenarios.Write(ScenarioOfTicks(2, checkpointInterval: 1, modules: $$"""
            { "id": "{{WarmthModule.Named}}", "version": "1.0.0" }
            """));

        var exitCode = RunTheVerb(
            path, new FakeClock(Now), new ModuleCatalog(() => new WarmthModule()), out _, out _);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(
                TheStoresOfDecimalNumbers(),
                Is.EqualTo(new[] { WarmthModule.DriftRate, WarmthModule.Warmth }));
        });
    }

    // A world whose state is whole numbers holds none of them, and says so with an empty list rather than
    // leaving the field out: a reader never has to tell a world of whole numbers from an older report.
    [Test]
    public void Report_OfARunOfAWorldOfWholeNumbersOnly_NamesNoStoreOfDecimalNumbers()
    {
        RunScenario(DiagLoad, out _, out _);

        Assert.That(TheStoresOfDecimalNumbers(), Is.Empty);
    }

    /// <summary>
    /// A world of decimal stores alone - nothing of it comes from an authority-tier assembly - is
    /// single-machine by what it holds, so the report says it is and names the store rather than a system.
    /// Catches a report that only ever looks at the tier its systems were built to.
    /// </summary>
    [Test]
    public void Report_OfARunOfAWorldOfDecimalStoresOnly_SaysItIsSingleMachine_NamingTheStoreAndNoSystem()
    {
        var path = _scenarios.Write(ScenarioOfTicks(2, checkpointInterval: 1, modules: $$"""
            { "id": "{{WarmthModule.Named}}", "version": "1.0.0" }
            """));

        var exitCode = RunTheVerb(
            path, new FakeClock(Now), new ModuleCatalog(() => new WarmthModule()), out _, out _);

        var single = TheReport().GetProperty("singleMachine");
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok));
            Assert.That(single.GetProperty("is").GetBoolean(), Is.True);
            Assert.That(TheSingleMachineSystems(), Is.Empty);
            Assert.That(single.GetProperty("why").GetString(), Does.Contain(WarmthModule.DriftRate));
        });
    }

    // A world a lockstep game's peers may all run says it is not single-machine, with no reason and no
    // system: a reader never has to tell such a world from a report that predates the field.
    [Test]
    public void Report_OfARunOfALockstepWorld_SaysItIsNotSingleMachine_WithNoReasonAndNoSystem()
    {
        RunScenario(DiagLoad, out _, out _);

        var single = TheReport().GetProperty("singleMachine");
        Assert.Multiple(() =>
        {
            Assert.That(single.GetProperty("is").GetBoolean(), Is.False);
            Assert.That(single.GetProperty("why").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(TheSingleMachineSystems(), Is.Empty);
        });
    }



    // Every field of a report that two runs of one scenario must agree on, as JSON text: everything but the
    // run's own ID and paths and the times, which the format says may differ.
    private static string WhatMayNotDiffer(JsonElement report)
    {
        var kept = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["formatVersion"] = report.GetProperty("formatVersion").GetRawText(),
            ["engine"] = report.GetProperty("engine").GetRawText(),
            ["scenario"] = report.GetProperty("scenario").GetRawText(),
            ["pass"] = report.GetProperty("pass").GetRawText(),
            ["metrics"] = report.GetProperty("metrics").GetRawText(),
            ["hashTrail"] = report.GetProperty("hashTrail").GetRawText(),
            ["errors"] = report.GetProperty("errors").GetRawText(),
            ["commands"] = report.GetProperty("commands").GetRawText(),
            ["reloads"] = report.GetProperty("reloads").GetRawText(),
            ["singleMachine"] = report.GetProperty("singleMachine").GetRawText(),
            ["code"] = report.GetProperty("run").GetProperty("code").GetRawText(),
            ["rejectedCommands"] = report.GetProperty("rejectedCommands").GetRawText(),
            ["ticks"] = report.GetProperty("tickTimes").GetProperty("ticks").GetRawText(),
            ["systems"] = string.Join(
                ", ",
                report.GetProperty("systems").EnumerateArray().Select(system => string.Join(
                    " ",
                    system.GetProperty("system").GetString(),
                    system.GetProperty("module").GetString(),
                    system.GetProperty("phase").GetString()))),
        };

        return string.Join("\n", kept.Select(field => $"{field.Key}: {field.Value}"));
    }

    private static (string System, string Module, string Phase) Reported(JsonElement system) =>
        (system.GetProperty("system").GetString()!,
            system.GetProperty("module").GetString()!,
            system.GetProperty("phase").GetString()!);

    private static long[] TheThreeTimes(JsonElement times) =>
    [
        times.GetProperty("medianNanoseconds").GetInt64(),
        times.GetProperty("percentile99Nanoseconds").GetInt64(),
        times.GetProperty("maximumNanoseconds").GetInt64(),
    ];

    private static string[] TheModules(JsonElement report) =>
    [
        .. report.GetProperty("scenario").GetProperty("modules").EnumerateArray()
            .Select(module => $"{module.GetProperty("id").GetString()} {module.GetProperty("version").GetString()}"),
    ];

    private static JsonElement ReportIn(string folder) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;

    private static string ScenarioOfTicks(
        int ticks, int checkpointInterval, string modules = """{ "id": "diag:load", "version": "1.0.0" }""") =>
        $$"""
        {
          "formatVersion": 2,
          "name": "test:diag-load",
          "modules": [{{modules}}],
          "seed": 7,
          "ticks": {{ticks}},
          "settings": { "checkpointInterval": {{checkpointInterval}} }
        }
        """;

    private static ModuleCatalog CatalogOfTheThrowingModule() => new(() => new ThrowingModule(failsAt: 3));

    private static string ScenarioOfTheThrowingModule() =>
        ScenarioOfTicks(6, checkpointInterval: 1, modules: $$"""
            { "id": "{{ThrowingModule.Named}}", "version": "1.0.0" }
            """);

    private string[] FilesOfTheRun() =>
        [.. Directory.GetFiles(_runs.Runs()[0]).Select(Path.GetFileName).Order(StringComparer.Ordinal)!];

    private JsonElement TheReport() => ReportIn(_runs.Runs()[0]);

    private string[] TheSingleMachineSystems() =>
    [
        .. TheReport().GetProperty("singleMachine").GetProperty("systems").EnumerateArray()
            .Select(system => system.GetString()!),
    ];

    private string[] TheStoresOfDecimalNumbers() =>
    [
        .. TheReport().GetProperty("storesOfDecimalNumbers").EnumerateArray()
            .Select(store => store.GetString()!),
    ];

    private JsonElement TheRunsFile(string name) =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_runs.Runs()[0], name))).RootElement;

    private JsonElement[] TheLogLines() =>
    [
        .. File.ReadAllLines(Path.Combine(_runs.Runs()[0], "log.jsonl"))
            .Where(line => line.Length > 0)
            .Select(line => JsonDocument.Parse(line).RootElement),
    ];

    private int RunScenario(string text, out string output, out string error, params string[] options) =>
        RunTheVerb(_scenarios.Write(text), new FakeClock(Now), ModuleCatalog.OfTheEngine, out output, out error, options);

    private int RunTheVerb(string path, TimeProvider time, out string output, out string error) =>
        RunTheVerb(path, time, ModuleCatalog.OfTheEngine, out output, out error);

    private int RunTheVerb(
        string path, TimeProvider time, ModuleCatalog catalog, out string output, out string error,
        params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", OneThread, .. options], written, problems, time, catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
