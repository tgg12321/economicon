// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Persistence;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The failure bundle <c>econ run</c> leaves beside its report when a tick did not hold (design section 9):
/// that a failing run writes one for its first failure while the report goes on listing the rest, that a run
/// which held writes none, and what the report says about the bundle it wrote. The mod's own module stands
/// in for a game's: its rule is registered through the public API alone.
/// </summary>
public class RunBundleTests
{
    private const int Ticks = 6;

    // The workshop builds one widget more than the tick's number, so a workshop with room for three breaks
    // its rule on the first tick that builds four.
    private const int Capacity = 3;
    private const int TheTickTheRuleBreaks = 3;

    private const string TheMod = "testmod:mod";
    private const string TheRule = "testmod:within-capacity";
    private const string TheScenario = "test:bundles";

    // A hash no world of this scenario reaches, so the claim about it is a failure of the tick it names.
    private const string NoWorldsHash = "0000000000000000";
    private const int TheTickTheClaimFails = 1;

    // No scenario here splits its work, so each run is given the one thread that calls it.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 14, 6, 0, 0, TimeSpan.Zero);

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
    /// A run whose rule broke leaves a bundle of that failure: the rule, the part of the world it came out
    /// of, that part's module, the tick and what was said, beside the run it belongs to.
    /// </summary>
    [Test]
    public void Run_OfAScenarioWhoseRuleBreaks_BundlesTheBrokenRuleWithTheRunItBelongsTo()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        RunTheVerb(path, TheCatalog(capacity: Capacity), out _, out _);

        var bundle = TheBundle();
        Assert.Multiple(() =>
        {
            Assert.That(bundle.Failure.Kind, Is.EqualTo(BundledFailure.BrokenRule));
            Assert.That(bundle.Failure.Tick, Is.EqualTo(TheTickTheRuleBreaks));
            Assert.That(bundle.Failure.Rule, Is.EqualTo(TheRule));
            Assert.That(bundle.Failure.Source, Is.EqualTo(TheRule));
            Assert.That(bundle.Failure.Module, Is.EqualTo(TheMod));
            Assert.That(bundle.Failure.Message, Does.Contain("room for"));
            Assert.That(bundle.RunId, Is.EqualTo(TheRunId()));
            Assert.That(bundle.Scenario, Is.EqualTo(TheScenario));
        });
    }

    /// <summary>
    /// The first failure is the one at the lowest tick, whichever kind of failure it is: a claim that did
    /// not hold at tick 1 is bundled over a rule that broke at tick 3, and the report goes on listing both.
    /// </summary>
    [Test]
    public void Run_OfAScenarioFailingAClaimBeforeItsRuleBroke_BundlesTheClaim_AndReportsBothFailures()
    {
        var path = _scenarios.Write(TheWorkshopScenario(claims: TheHashClaim(TheTickTheClaimFails)));

        RunTheVerb(path, TheCatalog(capacity: Capacity), out _, out _);

        var bundle = TheBundle();
        Assert.Multiple(() =>
        {
            Assert.That(bundle.Failure.Kind, Is.EqualTo(BundledFailure.FailedClaim));
            Assert.That(bundle.Failure.Tick, Is.EqualTo(TheTickTheClaimFails));
            Assert.That(bundle.Failure.Rule, Is.EqualTo("hash"));
            Assert.That(TheReport().GetProperty("brokenRules").GetArrayLength(), Is.EqualTo(1));
            Assert.That(TheClaimsThatFailed(), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// What the report says about the bundle, so an agent reading the run folder finds it: its name, how
    /// long writing it took, and how many times the run re-simulated its world to make it.
    /// </summary>
    [Test]
    public void Report_OfARunWhoseRuleBroke_NamesTheBundleAndWhatItCost()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        RunTheVerb(path, TheCatalog(capacity: Capacity), out _, out _);

        var bundle = TheReport().GetProperty("bundle");
        Assert.Multiple(() =>
        {
            Assert.That(bundle.GetProperty("file").GetString(), Is.EqualTo("failure.ebun"));
            Assert.That(bundle.GetProperty("milliseconds").GetInt64(), Is.GreaterThanOrEqualTo(0));
            Assert.That(bundle.GetProperty("reSimulations").GetInt32(), Is.EqualTo(1));
            Assert.That(bundle.GetProperty("difference").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    // A run that held has no failure to bundle, so it writes no bundle and re-simulates nothing: the whole
    // cost of bundling falls on the runs that failed (goal.md, Failure bundles).
    [Test]
    public void Run_OfAScenarioThatHeld_WritesNoBundle_AndReSimulatesNothing()
    {
        var path = _scenarios.Write(TheWorkshopScenario());

        RunTheVerb(path, TheCatalog(), out _, out _);

        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(_runs.Runs()[0], "failure.ebun")), Is.False);
            var bundle = TheReport().GetProperty("bundle");
            Assert.That(bundle.GetProperty("file").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(bundle.GetProperty("reSimulations").GetInt32(), Is.Zero);
        });
    }

    private static ModuleCatalog TheCatalog(long capacity = long.MaxValue) =>
        new(
            () => new DiagModule(),
            () => new TestMod.WorkshopModule { Capacity = capacity });

    private static string TheHashClaim(int tick) =>
        $$"""{ "hash": "{{NoWorldsHash}}", "tick": {{tick.ToString(null as IFormatProvider)}} }""";

    // The mod's workshop beside the engine module it depends on, with whichever claims the test needs.
    private static string TheWorkshopScenario(string claims = "") =>
        $$"""
        {
          "formatVersion": 2,
          "name": "{{TheScenario}}",
          "modules": [
            { "id": "diag:load", "version": "1.0.0" },
            { "id": "{{TheMod}}", "version": "2.1.0" }
          ],
          "seed": 7,
          "ticks": {{Ticks}},
          "settings": { },
          "assertions": [{{claims}}]
        }
        """;

    private string TheRunId() => Path.GetFileName(_runs.Runs()[0]);

    private FailureBundle TheBundle()
    {
        using var file = File.OpenRead(Path.Combine(_runs.Runs()[0], "failure.ebun"));
        return FailureBundle.ReadFrom(file, new FailureBundleReadLimits());
    }

    private int TheClaimsThatFailed() =>
        TheReport().GetProperty("assertions").EnumerateArray()
            .Count(claim => !claim.GetProperty("pass").GetBoolean());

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
