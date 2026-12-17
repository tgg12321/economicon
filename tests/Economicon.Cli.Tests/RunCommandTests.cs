// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The verb <c>econ run &lt;scenario&gt;</c> and the two things it is given: a scenario file, which is
/// external data and refused whenever it is not one, and the module catalog, which holds the modules a
/// scenario may name. Everything here goes through the one entry point a host calls, with the catalog a
/// test hands in standing for the binary's own.
/// </summary>
public class RunCommandTests
{
    // Every run that gets past the file and the catalog writes a run folder, so every test gives the verb
    // one of its own under the machine's temporary folder and never the "runs" folder beside the tests.
    private RunsFolder _runs = null!;

    // Design section 9: 0 ok, 2 usage error (a bad scenario file, a refused module, a bad command line).
    private const int Ok = 0;
    private const int UsageError = 2;

    private const int Ticks = 3;

    // No scenario in these tests splits its work, so each run is given the one thread that calls it rather
    // than a pool of the machine's cores: a fixture of these runs would otherwise start one such pool per
    // test, and the whole fast suite would be contending for threads nothing uses.
    private const string OneThread = "1";


    // The scenario every test here starts from: the engine's own diagnostics load, three ticks of it.
    private const string DiagLoad = """
        {
          "formatVersion": 2,
          "name": "test:diag-load",
          "modules": [{ "id": "diag:load", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 3
        }
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 9, 18, 0, 0, TimeSpan.Zero);

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Run_WithAScenarioOfTheEnginesOwnModules_ExitsZero_AndSaysWhatItRan()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(DiagLoad);

        var exitCode = RunScenario(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain("test:diag-load").And.Contain("3"));
        });
    }

    // The ticks are run by the entry point itself, so a scenario's tick count is what its world advances.
    [Test]
    public void Run_WithAScenarioOfTicks_AdvancesTheWorldThatManyTicks()
    {
        using var scenarios = ScenarioFolder.Create();
        var ticked = 0;
        var path = scenarios.Write(ScenarioOf(TickCountingModule.Named));

        var exitCode = RunScenario(path, CatalogWith(() => new TickCountingModule(() => ticked++)), out _, out var error);

        Assert.That((exitCode, error, ticked), Is.EqualTo((Ok, string.Empty, Ticks)));
    }

    // Every reason a scenario file is not one, with the file and the field or position the reader names.
    // A file is read and refused whole before anything is built, so no world and no tick ever sees it.
    [TestCase("", "position 0", TestName = "Run_WithAnEmptyFile_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a",,}""", "line 1", "position 35", TestName = "Run_WithTextThatIsNotJson_ExitsTwo")]
    [TestCase("[]", "a scenario is a JSON object", TestName = "Run_WithJsonThatIsNotAnObject_ExitsTwo")]
    [TestCase("""{"name":"test:a","seed":1,"ticks":1,"modules":[]}""", "formatVersion", TestName = "Run_WithNoFormatVersion_ExitsTwo")]
    [TestCase("""{"formatVersion":4,"name":"test:a","seed":1,"ticks":1,"modules":[]}""", "formatVersion", "4", "3", TestName = "Run_WithAFormatVersionThisEngineDoesNotRead_ExitsTwo")]
    [TestCase("""{"formatVersion":1,"name":"test:a","seed":1,"ticks":1,"modules":[]}""", "formatVersion", "1", "2", TestName = "Run_WithAFormatVersionOlderThanAnyThisEngineReads_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"packs":["pack"]}""", "packs", "3", "2", TestName = "Run_WithPacksInAFormatBeforeTheyExisted_ExitsTwo")]
    [TestCase("""{"formatVersion":3,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"packs":[" "]}""", "packs[0]", TestName = "Run_WithAPackEntryThatNamesNoPack_ExitsTwo")]
    [TestCase("""{"formatVersion":"one","name":"test:a","seed":1,"ticks":1,"modules":[]}""", "formatVersion", TestName = "Run_WithAFormatVersionThatIsNotAWholeNumber_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"modules":[{"id":"diag:load","version":"1.0.0"}]}""", "ticks", TestName = "Run_WithARequiredFieldMissing_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"frobnicate":3}""", "frobnicate", TestName = "Run_WithAFieldTheFormatDoesNotHave_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":"ten","modules":[{"id":"diag:load","version":"1.0.0"}]}""", "ticks", TestName = "Run_WithAFieldOfTheWrongType_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":0,"modules":[{"id":"diag:load","version":"1.0.0"}]}""", "ticks", "0", TestName = "Run_WithATickCountUnderOne_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":-1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}]}""", "seed", TestName = "Run_WithASeedOutsideTheRangeItHolds_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[]}""", "modules", TestName = "Run_WithNoModules_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"diag-load","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}]}""", "name", "pack:name", TestName = "Run_WithAScenarioNameThatIsNotNamespaced_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"load","version":"1.0.0"}]}""", "modules[0].id", "pack:name", TestName = "Run_WithAModuleIdThatIsNotNamespaced_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"one"}]}""", "modules[0].version", "one", TestName = "Run_WithAModuleVersionThatIsNotThreeNumbers_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"settings":{"checkpointInterval":0}}""", "checkpointInterval", "0", TestName = "Run_WithASettingOutOfRange_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"settings":{"maximumEntities":0}}""", "maximumEntities", "0", TestName = "Run_WithAnEntityBoundUnderOne_ExitsTwo")]
    // The engine's own numbers for a world are content, and only content: a scenario that named one of them
    // would leave two places setting one value, and nothing to say which of the two a world ran on. The
    // settings block has no such field, and a file writing one is refused by name (goal.md, T4).
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"settings":{"chunkSize":64}}""", "chunkSize", TestName = "Run_WithAWorldSettingOnlyContentNames_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"select":"diag:widgets/0#1#2/1","expected":1}]}""", "assertions[0].select", "entity", "slot#reuse", TestName = "Run_WithASelectorWhoseEntityIsNotASlotAndAReuse_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"tick":0}]}""", "assertions[0]", TestName = "Run_WithAnAssertionThatSelectsNothing_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"hash":"0123456789abcdef","select":"diag:widgets/0/1","expected":1}]}""", "assertions[0]", TestName = "Run_WithAnAssertionOfBothAHashAndASelector_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"select":"diag:widgets/0/1"}]}""", "assertions[0]", "expected", TestName = "Run_WithASelectorAndNoExpectedValue_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"select":"diag:widgets/0","expected":1}]}""", "assertions[0].select", "diag:widgets/0", "pack:name/row/field", TestName = "Run_WithASelectorOfTooFewParts_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"select":"diag:widgets/0/1/2","expected":1}]}""", "assertions[0].select", "pack:name/row/field", TestName = "Run_WithASelectorOfTooManyParts_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"select":"diag:widgets","expected":1}]}""", "assertions[0].select", "diag:widgets", "more than one value", TestName = "Run_WithAClaimOnAWholeStore_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"select":"0#1","expected":1}]}""", "assertions[0].select", "0#1", "more than one value", TestName = "Run_WithAClaimOnAnEntityOnItsOwn_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"select":"metric/engine:tick-count","expected":1}]}""", "assertions[0].select", "metric/engine:tick-count", "more than one value", TestName = "Run_WithAClaimOnAMetricSeries_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"select":"widgets/0/1","expected":1}]}""", "assertions[0].select", "widgets", "pack:name", TestName = "Run_WithASelectorWhoseStoreIsNotNamespaced_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"select":"diag:widgets/one/1","expected":1}]}""", "assertions[0].select", "row", "one", TestName = "Run_WithASelectorWhoseRowIsNotAWholeNumber_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"select":"diag:widgets/-1/1","expected":1}]}""", "assertions[0].select", "row", "-1", TestName = "Run_WithASelectorWhoseRowIsNegative_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"select":"diag:widgets/0/built","expected":1}]}""", "assertions[0].select", "field", "built", TestName = "Run_WithASelectorWhoseFieldIsNotAWholeNumber_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"hash":"nothexdigits"}]}""", "assertions[0].hash", "nothexdigits", TestName = "Run_WithAHashThatIsNotSixteenHexDigits_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":1,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"hash":"0x0123456789abcde"}]}""", "assertions[0].hash", TestName = "Run_WithAHashWrittenAsAHexLiteral_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":3,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"hash":"0123456789abcdef","tick":3}]}""", "assertions[0].tick", "3", TestName = "Run_WithAnAssertionTickPastTheTickCount_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":3,"modules":[{"id":"diag:load","version":"1.0.0"}],"assertions":[{"hash":"0123456789abcdef","tick":-1}]}""", "assertions[0].tick", "-1", TestName = "Run_WithAnAssertionTickBelowZero_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":3,"modules":[{"id":"diag:load","version":"1.0.0"}],"slots":0}""", "slots", "0", TestName = "Run_WithASlotCountUnderOne_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":3,"modules":[{"id":"diag:load","version":"1.0.0"}],"commands":[{"afterTick":0,"type":"a:b","payload":"00"}]}""", "commands[0].slot", TestName = "Run_WithAScriptedCommandWithNoSlot_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":3,"modules":[{"id":"diag:load","version":"1.0.0"}],"commands":[{"slot":1,"afterTick":0,"type":"a:b","payload":"00"}]}""", "commands[0].slot", "1", TestName = "Run_WithAScriptedCommandOfASlotTheScenarioHasNot_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":3,"modules":[{"id":"diag:load","version":"1.0.0"}],"commands":[{"slot":0,"afterTick":2,"type":"a:b","payload":"00"}]}""", "commands[0].afterTick", "2", TestName = "Run_WithAScriptedCommandWhoseTargetTickIsPastTheRun_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":3,"modules":[{"id":"diag:load","version":"1.0.0"}],"commands":[{"slot":0,"afterTick":-1,"type":"a:b","payload":"00"}]}""", "commands[0].afterTick", "-1", TestName = "Run_WithAScriptedCommandSubmittedBeforeTheFirstTick_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":3,"modules":[{"id":"diag:load","version":"1.0.0"}],"commands":[{"slot":0,"afterTick":0,"type":"b","payload":"00"}]}""", "commands[0].type", "pack:name", TestName = "Run_WithAScriptedCommandTypeThatIsNotNamespaced_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":3,"modules":[{"id":"diag:load","version":"1.0.0"}],"commands":[{"slot":0,"afterTick":0,"type":"a:b","payload":"0g"}]}""", "commands[0].payload", "0g", TestName = "Run_WithAScriptedPayloadThatIsNotHexadecimal_ExitsTwo")]
    [TestCase("""{"formatVersion":2,"name":"test:a","seed":1,"ticks":3,"modules":[{"id":"diag:load","version":"1.0.0"}],"commands":[{"slot":0,"afterTick":0,"type":"a:b","payload":"000"}]}""", "commands[0].payload", TestName = "Run_WithAScriptedPayloadOfAnOddNumberOfDigits_ExitsTwo")]
    public void Run_WithAFileThatIsNotAScenario_ExitsTwo_NamingTheFileAndWhatIsWrong(
        string text, params string[] whatItMustSay)
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(text);

        var exitCode = RunScenario(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(output, Is.Empty);
            Assert.That(error, Does.Contain(path));
            foreach (var said in whatItMustSay)
            {
                Assert.That(error, Does.Contain(said));
            }
        });
    }

    [Test]
    public void Run_WithAFileThatIsNotThere_ExitsTwo_NamingIt()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.PathOf("nothing-here.json");

        var exitCode = RunScenario(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(output, Is.Empty);
            Assert.That(error, Does.Contain(path));
        });
    }

    // An editor on Windows writes the mark by default, and a scenario file is written by hand.
    [Test]
    public void Run_WithAScenarioFileWrittenWithAByteOrderMark_RunsIt()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(DiagLoad, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        var exitCode = RunScenario(path, out _, out var error);

        Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
    }

    [Test]
    public void Run_WithAModuleTheCatalogDoesNotHave_ExitsTwo_NamingThatModuleAndItsVersion()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ScenarioOf("""{ "id": "nope:mod", "version": "4.5.6" }"""));

        var exitCode = RunScenario(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(output, Is.Empty);
            Assert.That(error, Does.Contain("nope:mod").And.Contain("4.5.6").And.Contain("diag:load"));
        });
    }

    // Exact match is the rule: the same module at another version is a different module to a scenario, a
    // replay or a session, so both versions are named and nothing runs.
    [Test]
    public void Run_WithAModuleAtAVersionTheCatalogDoesNotHave_ExitsTwo_NamingBothVersions()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ScenarioOf("""{ "id": "diag:load", "version": "9.9.9" }"""));

        var exitCode = RunScenario(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(output, Is.Empty);
            Assert.That(error, Does.Contain("diag:load").And.Contain("9.9.9").And.Contain("1.0.0"));
        });
    }

    // A refused module is refused before anything is built, so the module that was in the catalog never
    // registers and no tick of it runs.
    [Test]
    public void Run_WithOneModuleRefused_RunsNoTickOfTheOtherModule()
    {
        using var scenarios = ScenarioFolder.Create();
        var ticked = 0;
        var path = scenarios.Write(ScenarioOf(TickCountingModule.Named, """{ "id": "nope:mod", "version": "1.0.0" }"""));

        var exitCode = RunScenario(path, CatalogWith(() => new TickCountingModule(() => ticked++)), out _, out var error);

        Assert.That((exitCode, ticked), Is.EqualTo((UsageError, 0)));
        Assert.That(error, Does.Contain("nope:mod"));
    }

    // A world is built from its modules, so a scenario that names one without the module it depends on is a
    // scenario that cannot run, and the module it is missing is named.
    [Test]
    public void Run_WithAModuleWhoseDependencyTheScenarioDoesNotName_ExitsTwo_NamingWhatIsMissing()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ScenarioOf("""{ "id": "testmod:mod", "version": "2.1.0" }"""));

        var exitCode = RunScenario(path, TheModInTheCatalog, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(output, Is.Empty);
            Assert.That(error, Does.Contain("testmod:mod").And.Contain("diag:load"));
        });
    }

    // What a mod gets: its module in the catalog a host hands the entry point, and a scenario file of its own
    // naming it. Nothing of the mod is in the engine's own catalog.
    [Test]
    public void Run_WithAModsModuleInTheCatalog_RunsTheScenarioThatNamesIt()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ScenarioOf(
            """{ "id": "diag:load", "version": "1.0.0" }""", """{ "id": "testmod:mod", "version": "2.1.0" }"""));

        var exitCode = RunScenario(path, TheModInTheCatalog, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain("test:diag-load"));
        });
    }

    // The binary's own catalog: the engine's synthetic modules and nothing else, whatever a scenario names.
    [Test]
    public void Run_WithAModsModuleThroughTheBinarysCatalog_ExitsTwo_NamingTheModuleAndItsVersion()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ScenarioOf("""{ "id": "testmod:mod", "version": "2.1.0" }"""));
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["run", path, "--runs", _runs.Path, "--threads", OneThread], output, error, new FakeClock(Now));

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(output.ToString(), Is.Empty);
            Assert.That(error.ToString(), Does.Contain("testmod:mod").And.Contain("2.1.0"));
        });
    }

    // The engine's other synthetic module, through the binary's catalog: what the owner's own econ runs.
    [Test]
    public void Run_WithTheEnginesScheduleLoadThroughTheBinarysCatalog_ExitsZero()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(ScenarioOf("engine:schedule-load"));
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["run", path, "--runs", _runs.Path, "--threads", OneThread], output, error, new FakeClock(Now));

        Assert.That((exitCode, error.ToString()), Is.EqualTo((Ok, string.Empty)));
    }

    // One module instance per world: a world owns everything its ticks touch, so two runs of one scenario
    // may not share a module object, and a sweep of many worlds (T9) may not either.
    [Test]
    public void Run_TwiceWithOneCatalog_BuildsTheModuleAgainForEachRun()
    {
        using var scenarios = ScenarioFolder.Create();
        var built = 0;
        var catalog = CatalogWith(() =>
        {
            built++;
            return new DiagModule();
        });
        var path = scenarios.Write(DiagLoad);
        var madeForTheCatalogItself = built;

        RunScenario(path, catalog, out _, out _);
        RunScenario(path, catalog, out _, out _);

        // One module made when the catalog read its ID and version, and one more for each run's own world.
        Assert.That((madeForTheCatalogItself, built), Is.EqualTo((1, 3)));
    }

    [Test]
    public void Run_WithTheScenarioTheEngineShips_RunsIt()
    {
        var shipped = Path.Combine(AppContext.BaseDirectory, "scenarios", "diag-load.json");
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["run", shipped, "--runs", _runs.Path, "--threads", OneThread], output, error, new FakeClock(Now));

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error.ToString()), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output.ToString(), Does.Contain("engine:diag-load"));
        });
    }

    // A world's results may not depend on the machine's core count, so how many threads a run's systems may
    // split their work across is the verb's to be told, as econ diag is told it.
    [Test]
    public void Run_WithTheThreadsItIsGiven_RunsTheScenarioOnThatManyThreads()
    {
        using var scenarios = ScenarioFolder.Create();
        var path = scenarios.Write(DiagLoad);
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", "2"], output, error, new FakeClock(Now),
            ModuleCatalog.OfTheEngine);

        Assert.That((exitCode, error.ToString()), Is.EqualTo((Ok, string.Empty)));
    }

    [TestCase(TestName = "Run_WithNoScenarioFile_ExitsTwo_AndPrintsTheUsage")]
    [TestCase("--jsno", TestName = "Run_WithAnOptionItDoesNotKnow_ExitsTwo_AndPrintsTheUsage")]
    [TestCase("one.json", "two.json", TestName = "Run_WithTwoScenarioFiles_ExitsTwo_AndPrintsTheUsage")]
    [TestCase("one.json", "--threads", "0", TestName = "Run_WithAThreadCountUnderOne_ExitsTwo_AndPrintsTheUsage")]
    [TestCase("one.json", "--threads", "many", TestName = "Run_WithAThreadCountThatIsNoNumber_ExitsTwo_AndPrintsTheUsage")]
    [TestCase("one.json", "--runs", TestName = "Run_WithARunsFolderThatIsNotThere_ExitsTwo_AndPrintsTheUsage")]
    public void Run_WithACommandLineItDoesNotKnow_ExitsTwo_AndPrintsTheUsage(params string[] options)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(["run", .. options], output, error, new FakeClock(Now));

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(output.ToString(), Is.Empty);
            Assert.That(error.ToString(), Does.StartWith("Usage: econ run <scenario>"));
        });
    }

    [Test]
    public void ModuleCatalog_WithTwoModulesOfOneId_IsRefused()
    {
        var sameTwice = () => CatalogWith(() => new DiagModule(), () => new DiagModule());

        Assert.That(sameTwice, Throws.ArgumentException.With.Message.Contains("diag:load"));
    }

    private static ModuleCatalog TheModInTheCatalog =>
        CatalogWith(() => new DiagModule(), () => new TestMod.WorkshopModule());

    private static ModuleCatalog CatalogWith(params Func<IModule>[] modules) => new(modules);

    // A scenario of the given modules, each written as the file writes one, or as the ID of a module at
    // version 1.0.0.
    private static string ScenarioOf(params string[] modules) => DiagLoad.Replace(
        """[{ "id": "diag:load", "version": "1.0.0" }]""",
        $"[{string.Join(", ", modules.Select(AsAModuleOfTheFile))}]",
        StringComparison.Ordinal);

    private static string AsAModuleOfTheFile(string module) =>
        module.StartsWith('{') ? module : $$"""{ "id": "{{module}}", "version": "1.0.0" }""";

    private int RunScenario(string path, out string output, out string error) =>
        RunScenario(path, ModuleCatalog.OfTheEngine, out output, out error);

    private int RunScenario(string path, ModuleCatalog catalog, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", OneThread], written, problems, new FakeClock(Now), catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    /// <summary>
    /// A test-only module whose one system counts the ticks it runs, so a test can see whether a tick ran at
    /// all. No engine file names it: a test hands it in through the catalog, as a mod's is handed in.
    /// </summary>
    private sealed class TickCountingModule(Action onTick) : IModule
    {
        public const string Named = "countingmod:mod";

        public NamespacedId Id { get; } = new(Named);

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder) =>
            builder.AddSystem(new SystemDeclaration(
                new NamespacedId("countingmod:counter"), SystemPhase.Update, new Counter(onTick)));

        private sealed class Counter(Action onTick) : ISystem
        {
            public void Run(in SystemContext context) => onTick();
        }
    }
}
