// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ run</c> does with the rules a world is held to: the scenario's two settings for them, the
/// exit code a broken rule earns, what <c>report.json</c> says about the rules the world has and the ones it
/// broke, and that a number a tick could not hold is a broken rule while the rules are checked and an engine
/// error while they are not (goal.md, <c>Failures in the run report</c>). The mod's own module stands in for
/// a game's: its rule is registered through the public API alone.
/// </summary>
public class RunInvariantTests
{
    private const int Ok = 0;
    private const int ScenarioFailed = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;

    // Design section 9's own default, which the scenario format documents: a run whose file says nothing
    // about how many log lines a failure bundle keeps keeps this many.
    private const int DocumentedBundleLogLines = 100;

    private const int Ticks = 6;

    // The workshop builds one widget more than the tick's number, so a workshop with room for three breaks
    // its rule on the first tick that builds four.
    private const int Capacity = 3;
    private const int TheTickTheRuleBreaks = 3;

    // Widgets enough that the fourth tick's batch cannot be added to them: the workshop holds all but three
    // of what a count can hold, so ticks 0 and 1 add 1 and 2 and tick 2's 3 leaves the range.
    private const long AlmostTooManyWidgets = long.MaxValue - 3;
    private const int TheTickThatOverflows = 2;

    private const string TheMod = "testmod:mod";
    private const string TheWorkshop = "testmod:workshop";
    private const string TheRule = "testmod:within-capacity";

    // The engine's own rule: that every number a tick works out stays inside the range its type holds.
    private const string TheOverflowRule = "engine:overflow";

    // No scenario here splits its work, so each run is given the one thread that calls it rather than a pool
    // of the machine's cores.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 11, 6, 0, 0, TimeSpan.Zero);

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
    /// A broken rule is a failed check and not an engine error: exit 1, design section 9's code for an
    /// assertion or a check that did not hold.
    /// </summary>
    [Test]
    public void Run_OfAScenarioWhoseRuleBreaks_ExitsOne_AndSaysWhichRuleBrokeAndWhen()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        var exitCode = RunTheVerb(path, TheCatalog(capacity: Capacity), out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((ScenarioFailed, string.Empty)));
            Assert.That(output, Does.Contain(TheRule).And.Contain(TheMod).And.Contain("room for"));
        });
    }

    [Test]
    public void Report_OfARunWhoseRuleBroke_SaysFail_AndNamesTheRuleItsModuleTheTickAndTheMessage()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        RunTheVerb(path, TheCatalog(capacity: Capacity), out _, out _);

        var broken = TheBrokenRules();
        Assert.Multiple(() =>
        {
            Assert.That(TheReport().GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(broken, Has.Length.EqualTo(1));
            Assert.That(broken[0].Invariant, Is.EqualTo(TheRule));
            Assert.That(broken[0].Source, Is.EqualTo(TheRule));
            Assert.That(broken[0].Module, Is.EqualTo(TheMod));
            Assert.That(broken[0].Tick, Is.EqualTo(TheTickTheRuleBreaks));
            Assert.That(broken[0].Message, Does.Contain("room for"));
        });
    }

    /// <summary>
    /// The log is flushed when a rule breaks, as it is when a system throws: every line written before the
    /// failure is in the file, the failed tick's own included, so what the world was doing is readable.
    /// </summary>
    [Test]
    public void Run_OfAScenarioWhoseRuleBreaks_HoldsEveryLineWrittenBeforeTheFailure()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        RunTheVerb(path, TheCatalog(capacity: Capacity), out _, out _);

        Assert.That(TicksTheWorkshopLogged(), Is.EqualTo(TicksUpToAndIncluding(TheTickTheRuleBreaks)));
    }

    // A broken rule is not an engine error, so the errors list stays empty and the exit code is the lighter
    // of the two: a reader can tell a rule the world broke from a bug in a module.
    [Test]
    public void Report_OfARunWhoseRuleBroke_HoldsNoEngineError()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        RunTheVerb(path, TheCatalog(capacity: Capacity), out _, out _);

        Assert.That(TheReport().GetProperty("errors").GetArrayLength(), Is.Zero);
    }

    // With checks off the rule is never looked at, so the run that would have failed passes.
    [Test]
    public void Run_OfAScenarioWhoseRuleBreaksWithChecksOff_ExitsZero()
    {
        var path = _scenarios.Write(TheWorkshopScenario(checkInterval: 0));

        var exitCode = RunTheVerb(path, TheCatalog(capacity: Capacity), out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(TheBrokenRules(), Is.Empty);
        });
    }

    // Every seventh tick: the rule is broken from tick 3 on, and the check that finds it is tick 7's.
    [Test]
    public void Run_OfAScenarioCheckingEverySeventhTick_ReportsTheTickThatCheckedTheRule()
    {
        var path = _scenarios.Write(TheWorkshopScenario(ticks: 10, checkInterval: 7));

        var exitCode = RunTheVerb(path, TheCatalog(capacity: Capacity), out _, out _);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(TheBrokenRules()[0].Tick, Is.EqualTo(7));
        });
    }

    /// <summary>
    /// A number a system could not hold is the engine's own rule broken while the rules are checked: exit 1,
    /// reported as a broken rule naming <c>engine:overflow</c>, the system it came out of and that system's
    /// module, with the operation's own message.
    /// </summary>
    [Test]
    public void Run_OfASystemThatOverflowsWithChecksOn_ExitsOne_ReportingTheEnginesOverflowRuleAndTheSystem()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        var exitCode = RunTheVerb(path, TheCatalog(alreadyBuilt: AlmostTooManyWidgets), out _, out _);

        var broken = TheBrokenRules();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(broken, Has.Length.EqualTo(1));
            Assert.That(broken[0].Invariant, Is.EqualTo(TheOverflowRule));
            Assert.That(broken[0].Source, Is.EqualTo(TheWorkshop));
            Assert.That(broken[0].Module, Is.EqualTo(TheMod));
            Assert.That(broken[0].Tick, Is.EqualTo(TheTickThatOverflows));
            Assert.That(broken[0].Message, Is.Not.Empty);
            Assert.That(TheReport().GetProperty("errors").GetArrayLength(), Is.Zero);
        });
    }

    // With checks off there is no rule to report it as broken, so the overflow stays what it was before this
    // goal: an engine error, exit 3. It never wraps either way.
    [Test]
    public void Run_OfASystemThatOverflowsWithChecksOff_ExitsThree_AsAnEngineError()
    {
        var path = _scenarios.Write(TheWorkshopScenario(checkInterval: 0));

        var exitCode = RunTheVerb(path, TheCatalog(alreadyBuilt: AlmostTooManyWidgets), out _, out _);

        var errors = TheReport().GetProperty("errors").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(errors, Has.Length.EqualTo(1));
            Assert.That(errors[0].GetProperty("system").GetString(), Is.EqualTo(TheWorkshop));
            Assert.That(errors[0].GetProperty("tick").GetInt64(), Is.EqualTo(TheTickThatOverflows));
            Assert.That(TheBrokenRules(), Is.Empty);
        });
    }

    // Anything that is not an overflow is a bug in a module and stays an engine error whether the rules are
    // checked or not: only an overflow is reported as the engine's own rule broken.
    [Test]
    public void Run_OfASystemThatThrowsSomethingOtherThanAnOverflow_ExitsThree_WithNoBrokenRule()
    {
        var path = _scenarios.Write(TheThrowingScenario());

        var exitCode = RunTheVerb(path, new ModuleCatalog(() => new ThrowingModule(failsAt: 2)), out _, out _);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(TheBrokenRules(), Is.Empty);
        });
    }

    /// <summary>
    /// A bug inside an invariant is an engine error and not a broken rule: exit 3, so <c>econ run</c>'s
    /// exit 1 goes on meaning only that a rule the world was given did not hold. The report names the
    /// invariant and its module, because no system was running when it threw.
    /// </summary>
    [Test]
    public void Run_OfAModuleWhoseInvariantThrows_ExitsThree_NamingTheInvariantAndItsModule()
    {
        var path = _scenarios.Write(TheThrowingScenario());
        var catalog = new ModuleCatalog(() => new ThrowingModule(failsAt: 2, fromItsRule: true));

        var exitCode = RunTheVerb(path, catalog, out _, out _);

        var errors = TheReport().GetProperty("errors").EnumerateArray().ToArray();
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(errors, Has.Length.EqualTo(1));
            Assert.That(errors[0].GetProperty("system").GetString(), Is.EqualTo(ThrowingModule.RuleId));
            Assert.That(errors[0].GetProperty("module").GetString(), Is.EqualTo(ThrowingModule.Named));
            Assert.That(errors[0].GetProperty("tick").GetInt64(), Is.EqualTo(2));
            Assert.That(TheBrokenRules(), Is.Empty);
        });
    }

    /// <summary>
    /// The rules a world is held to are read off its report: every invariant with its ID and its module, in
    /// the world's check order, with how often the world checked and how many checks ran, so an agent sees
    /// what was checked and not only what broke.
    /// </summary>
    [Test]
    public void Report_OfARun_ListsTheWorldsRulesWithTheirIdsAndModules_AndHowManyChecksRan()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        RunTheVerb(path, TheCatalog(), out _, out _);

        var invariants = TheReport().GetProperty("invariants");
        Assert.Multiple(() =>
        {
            Assert.That(invariants.GetProperty("interval").GetInt32(), Is.EqualTo(1));
            Assert.That(invariants.GetProperty("checks").GetInt64(), Is.EqualTo(Ticks));
            Assert.That(TheRegisteredRules(), Is.EqualTo(new[] { $"{TheRule} {TheMod}" }));
        });
    }

    // With checks off the rules are still listed - the world has them - and no check ran.
    [Test]
    public void Report_OfARunWithChecksOff_ListsTheRulesAndSaysNoCheckRan()
    {
        var path = _scenarios.Write(TheWorkshopScenario(checkInterval: 0));

        RunTheVerb(path, TheCatalog(), out _, out _);

        var invariants = TheReport().GetProperty("invariants");
        Assert.Multiple(() =>
        {
            Assert.That(invariants.GetProperty("interval").GetInt32(), Is.Zero);
            Assert.That(invariants.GetProperty("checks").GetInt64(), Is.Zero);
            Assert.That(TheRegisteredRules(), Is.EqualTo(new[] { $"{TheRule} {TheMod}" }));
        });
    }

    // Only the checks that ran are counted: a run that stopped at the tick its rule broke checked up to and
    // including that tick.
    [Test]
    public void Report_OfARunWhoseRuleBroke_CountsTheChecksThatRanIncludingTheOneThatFoundIt()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        RunTheVerb(path, TheCatalog(capacity: Capacity), out _, out _);

        Assert.That(
            TheReport().GetProperty("invariants").GetProperty("checks").GetInt64(),
            Is.EqualTo(TheTickTheRuleBreaks + 1));
    }

    [Test]
    public void Report_OfAScenarioThatSetsTheTwoRuleSettings_SaysBothOfThem()
    {
        var path = _scenarios.Write(TheWorkshopScenario(checkInterval: 2, bundleLogLines: 7));

        RunTheVerb(path, TheCatalog(), out _, out _);

        var settings = TheReport().GetProperty("scenario").GetProperty("settings");
        Assert.Multiple(() =>
        {
            Assert.That(settings.GetProperty("checkInterval").GetInt32(), Is.EqualTo(2));
            Assert.That(settings.GetProperty("bundleLogLines").GetInt32(), Is.EqualTo(7));
        });
    }

    /// <summary>
    /// A file silent about the rules gets the documented defaults: no interval of its own, so the engine's
    /// own switch decides - every tick in a run that checks what its systems touch - and the bundle's
    /// documented number of log lines.
    /// </summary>
    [Test]
    public void Report_OfAScenarioSilentAboutTheRules_SaysNoIntervalOfItsOwnAndTheDocumentedLogLines()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        RunTheVerb(path, TheCatalog(), out _, out _);

        var settings = TheReport().GetProperty("scenario").GetProperty("settings");
        Assert.Multiple(() =>
        {
            Assert.That(settings.GetProperty("checkInterval").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(
                settings.GetProperty("bundleLogLines").GetInt32(), Is.EqualTo(DocumentedBundleLogLines));
            Assert.That(TheReport().GetProperty("invariants").GetProperty("interval").GetInt32(), Is.EqualTo(1));
        });
    }

    [Test]
    public void Run_WithAnExcessiveBundleLogLineCount_ExitsTwoNamingTheLimit()
    {
        var path = _scenarios.Write(TheWorkshopScenario(bundleLogLines: int.MaxValue));

        var exitCode = RunTheVerb(path, TheCatalog(), out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, output), Is.EqualTo((UsageError, string.Empty)));
            Assert.That(error, Does.Contain("bundleLogLines").And.Contain("10000"));
        });
    }

    // Both settings are numbers of things, so neither may be negative, and the refusal names the value.
    [TestCase("checkInterval", -1, TestName = "Run_WithACheckIntervalBelowZero_ExitsTwo")]
    [TestCase("bundleLogLines", -1, TestName = "Run_WithABundleLogLineCountBelowZero_ExitsTwo")]
    public void Run_WithARuleSettingBelowZero_ExitsTwo_NamingTheFieldAndTheValue(string field, int value)
    {
        var path = _scenarios.Write(TheWorkshopScenario(settings: $"\"{field}\": {value}"));

        var exitCode = RunTheVerb(path, TheCatalog(), out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, output), Is.EqualTo((UsageError, string.Empty)));
            Assert.That(error, Does.Contain(field).And.Contain(value.ToString(null as IFormatProvider)));
        });
    }

    /// <summary>
    /// What <c>--json</c> prints about the rules: the counts and a page of each list, so a world of a
    /// thousand rules cannot fill a shell (.claude/rules/visibility.md). Every one of them is in
    /// <c>report.json</c> whatever the page holds.
    /// </summary>
    [Test]
    public void Run_WithJsonOfARunWhoseRuleBroke_PrintsThePageAndTheTotalOfEachList()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        RunTheVerb(path, TheCatalog(capacity: Capacity), out var output, out _, "--json");

        var summary = JsonDocument.Parse(output).RootElement;
        var invariants = summary.GetProperty("invariants");
        var broken = summary.GetProperty("brokenRules");
        Assert.Multiple(() =>
        {
            Assert.That(summary.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(invariants.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(invariants.GetProperty("limit").GetInt32(), Is.EqualTo(20));
            Assert.That(invariants.GetProperty("checks").GetInt64(), Is.EqualTo(TheTickTheRuleBreaks + 1));
            Assert.That(invariants.GetProperty("listed").GetArrayLength(), Is.EqualTo(1));
            Assert.That(broken.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(broken.GetProperty("limit").GetInt32(), Is.EqualTo(20));
            Assert.That(
                broken.GetProperty("listed")[0].GetProperty("invariant").GetString(), Is.EqualTo(TheRule));
        });
    }

    // The page size is the scenario's, which is how a reader asks for more or fewer: a page of none lists
    // none and still says how many there were.
    [Test]
    public void Run_WithJsonAndAPageOfNone_ListsNoRuleButStillCountsThemAll()
    {
        var path = _scenarios.Write(TheWorkshopScenario(settings: "\"pageSize\": 1"));

        RunTheVerb(path, TheCatalog(capacity: Capacity), out var output, out _, "--json");

        var invariants = JsonDocument.Parse(output).RootElement.GetProperty("invariants");
        Assert.Multiple(() =>
        {
            Assert.That(invariants.GetProperty("limit").GetInt32(), Is.EqualTo(1));
            Assert.That(invariants.GetProperty("total").GetInt32(), Is.EqualTo(1));
        });
    }

    private static int[] TicksUpToAndIncluding(int tick) => [.. Enumerable.Range(0, tick + 1)];

    private static ModuleCatalog TheCatalog(long capacity = long.MaxValue, long alreadyBuilt = 0) =>
        new(
            () => new DiagModule(),
            () => new TestMod.WorkshopModule { Capacity = capacity, WidgetsAlreadyBuilt = alreadyBuilt });

    // The mod's workshop beside the engine module it depends on, with whichever settings the test needs.
    private static string TheWorkshopScenario(
        int ticks = Ticks, int? checkInterval = null, int? bundleLogLines = null, string? settings = null)
    {
        var said = new List<string>();
        if (checkInterval is { } interval)
        {
            said.Add($"\"checkInterval\": {interval.ToString(null as IFormatProvider)}");
        }

        if (bundleLogLines is { } lines)
        {
            said.Add($"\"bundleLogLines\": {lines.ToString(null as IFormatProvider)}");
        }

        if (settings is not null)
        {
            said.Add(settings);
        }

        return ScenarioOf(
            ticks,
            $$"""{ "id": "diag:load", "version": "1.0.0" }, { "id": "{{TheMod}}", "version": "2.1.0" }""",
            said);
    }

    private static string TheThrowingScenario() => ScenarioOf(
        Ticks, $$"""{ "id": "{{ThrowingModule.Named}}", "version": "1.0.0" }""", []);

    private static string ScenarioOf(int ticks, string modules, IReadOnlyList<string> settings) =>
        $$"""
        {
          "formatVersion": 2,
          "name": "test:rules",
          "modules": [{{modules}}],
          "seed": 7,
          "ticks": {{ticks.ToString(null as IFormatProvider)}},
          "settings": { {{string.Join(", ", settings)}} }
        }
        """;

    private (string Invariant, string Source, string Module, long Tick, string Message)[] TheBrokenRules() =>
        [.. TheReport().GetProperty("brokenRules").EnumerateArray()
            .Select(broken => (
                broken.GetProperty("invariant").GetString()!,
                broken.GetProperty("source").GetString()!,
                broken.GetProperty("module").GetString()!,
                broken.GetProperty("tick").GetInt64(),
                broken.GetProperty("message").GetString()!))];

    private string[] TheRegisteredRules() =>
        [.. TheReport().GetProperty("invariants").GetProperty("registered").EnumerateArray()
            .Select(rule =>
                $"{rule.GetProperty("invariant").GetString()} {rule.GetProperty("module").GetString()}")];

    private int[] TicksTheWorkshopLogged() =>
        [.. File.ReadAllLines(Path.Combine(_runs.Runs()[0], "log.jsonl"))
            .Where(line => line.Length > 0)
            .Select(line => JsonDocument.Parse(line).RootElement)
            .Where(line => string.Equals(
                line.GetProperty("system").GetString(), TheWorkshop, StringComparison.Ordinal))
            .Select(line => (int)line.GetProperty("tick").GetInt64())];

    private JsonElement TheReport() =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_runs.Runs()[0], "report.json"))).RootElement;

    private int RunTheVerb(
        string path, ModuleCatalog catalog, out string output, out string error, params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", OneThread, .. options],
            written, problems, new FakeClock(Now), catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }
}
