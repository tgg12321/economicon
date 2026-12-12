// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A mod reaching the whole run path (goal.md, "A mod can use it"): the scenario file
/// <c>testmods/TestMod</c> ships names the mod's own module and version and claims a value of the mod's own
/// table store by a <c>testmod:</c> selector, and the run that answers it goes through the one entry point a
/// host uses, with the mod's module in the catalog. The mod wrote the file and its module through the public
/// API of Economicon.Core and Economicon.Sim alone; no engine file names it.
/// </summary>
public class TestModScenarioTests
{
    private const int Ok = 0;
    private const int ScenarioFailed = 1;
    private const int UsageError = 2;

    // The mod's scenario splits no work, so the run is given the one thread that calls it rather than a pool
    // of the machine's cores (RunCommandTests says why).
    private const string OneThread = "1";

    // The claim of the shipped file that a changed expectation is made from, and what it becomes: shelf 0
    // holds one crate more per delivery, so four deliveries leave it four crates and never five.
    private const string TheClaimOfTheShippedFile = "\"expected\": 4";
    private const string TheClaimWithAnotherValue = "\"expected\": 5";

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 20, 0, 0, TimeSpan.Zero);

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
    public void Run_WithTheScenarioTheModShips_AndTheModInTheCatalog_ExitsZero()
    {
        var exitCode = RunTheModsScenario(TheScenarioTheModShips, TheMod, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain(TheScenarioName).And.Contain("Pass"));
        });
    }

    [Test]
    public void Run_WithTheScenarioTheModShips_AttributesTheModsSystemTimeToTheModsModule()
    {
        RunTheModsScenario(TheScenarioTheModShips, TheMod, out _, out _);

        var system = TheReport().GetProperty("systems").EnumerateArray()
            .Single(ran => string.Equals(
                ran.GetProperty("system").GetString(), StockroomModule.System.ToString(), StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(system.GetProperty("module").GetString(), Is.EqualTo(TheModsModule));
            Assert.That(system.GetProperty("maximumNanoseconds").GetInt64(), Is.GreaterThanOrEqualTo(0));
        });
    }

    [Test]
    public void Run_WithTheScenarioTheModShips_ListsTheModsMetricSeries()
    {
        RunTheModsScenario(TheScenarioTheModShips, TheMod, out _, out _);

        var series = TheReport().GetProperty("metrics").EnumerateArray()
            .Single(metric => string.Equals(
                metric.GetProperty("name").GetString(), StockroomModule.CratesDelivered, StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            Assert.That(series.GetProperty("greatest").GetInt64(), Is.EqualTo(StockroomModule.CratesADelivery));
            Assert.That(series.GetProperty("last").GetInt64(), Is.EqualTo(StockroomModule.CratesADelivery));
            Assert.That(series.GetProperty("least").GetInt64(), Is.Zero, "the ticks between two deliveries");
        });
    }

    // The mod's own file with one expected value changed: the claim is in the report with both values, the
    // run exits 1, and what it prints names the claim that did not hold.
    [Test]
    public void Run_WithTheModsScenarioWhoseExpectedValueWasChanged_ExitsOne_AndNamesThatClaim()
    {
        var changed = _scenarios.Write(
            File.ReadAllText(TheScenarioTheModShips).Replace(
                TheClaimOfTheShippedFile, TheClaimWithAnotherValue, StringComparison.Ordinal));

        var exitCode = RunTheModsScenario(changed, TheMod, out var output, out _);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(ScenarioFailed));
            Assert.That(output, Does.Contain(TheChangedClaim).And.Contain("expected 5, was 4"));
            Assert.That(TheClaim(TheChangedClaim).GetProperty("pass").GetBoolean(), Is.False);
        });
    }

    // The same file through the catalog the econ binary runs with, which holds the engine's own modules and
    // no mod's: refused before a tick runs, naming the module it asks for and the version it asks for.
    [Test]
    public void Run_WithTheModsScenario_AndTheCatalogTheBinaryRunsWith_ExitsTwo_NamingTheModAndItsVersion()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["run", TheScenarioTheModShips, "--runs", _runs.Path, "--threads", OneThread], output, error,
            new FakeClock(Now));

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error.ToString(), Does.Contain(TheModsModule).And.Contain(TheModsVersion));
            Assert.That(_runs.Runs(), Is.Empty, "nothing ran, so there is no run folder");
        });
    }

    /// <summary>
    /// The mod reaching the sweep too: its own scenario file, swept over four seeds in this process on one
    /// worker pool, with the mod's module handed in through the catalog. The mod's deliveries do not depend
    /// on the seed, so every world holds; each world leaves a report of its own that lists the mod's metric
    /// series, which is what a mod author reads to see its own numbers over a sweep.
    /// </summary>
    [Test]
    public void Sweep_WithTheScenarioTheModShips_OverFourSeeds_ExitsZero_AndLeavesEveryWorldItsOwnReport()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            ["sweep", TheScenarioTheModShips, "--seeds", "1..4", "--runs", _runs.Path, "--threads", OneThread],
            output, error, new FakeClock(Now), TheMod);

        var sweep = TheReport();
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error.ToString()), Is.EqualTo((Ok, string.Empty)));
            Assert.That(sweep.GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(sweep.GetProperty("totals").GetProperty("worlds").GetInt32(), Is.EqualTo(4));
            Assert.That(sweep.GetProperty("totals").GetProperty("passed").GetInt32(), Is.EqualTo(4));
            Assert.That(TheModsSeriesOfEveryWorld(), Is.All.EqualTo(StockroomModule.CratesADelivery));
        });
    }

    // The greatest value the mod's own metric series was sampled at in each world of the sweep, read from
    // that world's own report: a mod's numbers are in the report of every world it ran in.
    private long[] TheModsSeriesOfEveryWorld() =>
        [.. Directory.GetDirectories(_runs.Runs()[0]).Order(StringComparer.Ordinal)
            .Select(folder => JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json")))
                .RootElement.GetProperty("metrics").EnumerateArray()
                .Single(metric => string.Equals(
                    metric.GetProperty("name").GetString(), StockroomModule.CratesDelivered, StringComparison.Ordinal))
                .GetProperty("greatest").GetInt64())];

    // The mod's module alone, as a host hands a mod's module in until the mod loader exists (M6).
    private static ModuleCatalog TheMod => new(() => new StockroomModule());

    private static string TheModsModule => StockroomModule.Named;

    private static string TheModsVersion => new StockroomModule().Version.ToString();

    private static string TheScenarioName => "testmod:stockroom-deliveries";

    // The claim of the shipped file whose expected value the failing run changed.
    private static string TheChangedClaim => $"{StockroomModule.Stock}/0/0";

    /// <summary>
    /// The scenario file the mod ships, where it travels beside the mod's assembly: a mod's own folder, so
    /// its files never land among the engine's (progress.md, T7).
    /// </summary>
    private static string TheScenarioTheModShips =>
        Path.Combine(AppContext.BaseDirectory, "testmod", "scenarios", "stockroom.json");

    private int RunTheModsScenario(
        string scenario, ModuleCatalog catalog, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", scenario, "--runs", _runs.Path, "--threads", OneThread], written, problems,
            new FakeClock(Now), catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private JsonElement TheReport() =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_runs.Runs()[0], "report.json"))).RootElement;

    private JsonElement TheClaim(string selector) =>
        TheReport().GetProperty("assertions").EnumerateArray()
            .Single(claim => string.Equals(
                claim.GetProperty("select").GetString(), selector, StringComparison.Ordinal));
}
