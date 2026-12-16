// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The desync demo from end to end, through the same entry point and module catalog the <c>econ</c> binary
/// runs on: the three shipped scenario files are run, each planted run is bisected against the unplanted one,
/// the two worlds bisect wrote at the tick they part ways in are diffed, and two runs of the unplanted file
/// are bisected to nothing at all. One test, because that is the one story the demo tells a player who sends
/// two runs in (work/m2-diff-bisect/goal.md, The whole demo through the binary's entry point).
/// </summary>
[TestFixture]
internal sealed class DesyncDemoTests
{
    private const int Ok = 0;
    private const int DifferencesFound = 1;

    /// <summary>The tick the demo plants its difference in, which lies between two of its checkpoints.</summary>
    private const long ThePlantedTick = 537;

    // No system of the demo splits its work, so every run and every re-simulation gets the calling thread.
    private const string OneThread = "1";

    private static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    private static string TheLedger => DesyncDemoModule.LedgerId.ToString();

    private static string TheStock => DesyncDemoModule.StockId.ToString();

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    /// <summary>
    /// What a desync report is made of, proved on the demo the repo ships: two run folders and nothing else
    /// name the tick, the store by its <c>pack:name</c>, the row or the entity, the field and both values,
    /// and two runs that agree say so. The bug this catches is the chain breaking at a seam the per-verb
    /// tests each stand on one side of - a demo whose plant no longer reaches the state, a bisect that
    /// reports a tick its snapshots do not stand at, or a diff that cannot read what bisect wrote.
    /// </summary>
    [Test]
    public void TheDesyncDemo_RunThenBisectedThenDiffed_NamesThePlantedTickTheStoreAndTheOneFieldThatMoved()
    {
        var unplanted = TheRunOf("desync-off.json");
        var table = TheRunOf("desync-table.json");
        var component = TheRunOf("desync-component.json");
        var unplantedAgain = TheRunOf("desync-off.json");

        var ledgerPlant = TheBisectOf(unplanted, table, Path.Combine(_runs.Path, "ledger-split"));
        var stockPlant = TheBisectOf(unplanted, component, Path.Combine(_runs.Path, "stock-split"));
        var neither = TheBisectOf(unplanted, unplantedAgain, snapshotsInto: null);
        var diffed = TheDiffOf(ledgerPlant.Report.GetProperty("snapshots"));

        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { unplanted, table, component, unplantedAgain },
                Is.Unique,
                "each of the four runs recorded a folder of its own");

            Assert.That(ledgerPlant.Code, Is.EqualTo(DifferencesFound), ledgerPlant.Problem);
            Assert.That(TheTickOf(ledgerPlant.Report), Is.EqualTo(ThePlantedTick));
            Assert.That(TheStoresOf(ledgerPlant.Report), Is.EqualTo(new[] { TheLedger }));
            Assert.That(
                TheOnlyDifferenceIn(ThePageOf(ledgerPlant.Report)).GetProperty("row").GetInt32(),
                Is.EqualTo(DesyncDemoModule.PlantedRow));

            Assert.That(stockPlant.Code, Is.EqualTo(DifferencesFound), stockPlant.Problem);
            Assert.That(TheTickOf(stockPlant.Report), Is.EqualTo(ThePlantedTick));
            Assert.That(TheStoresOf(stockPlant.Report), Is.EqualTo(new[] { TheStock }));
            Assert.That(
                TheOnlyDifferenceIn(ThePageOf(stockPlant.Report)).GetProperty("entity").GetString(),
                Does.StartWith(TheEntityPlantedIn));

            Assert.That(neither.Code, Is.EqualTo(Ok), neither.Problem);
            Assert.That(TheTickOf(neither.Report), Is.Null);
            Assert.That(neither.Report.GetProperty("snapshots").ValueKind, Is.EqualTo(JsonValueKind.Null));

            Assert.That(diffed.Code, Is.EqualTo(DifferencesFound), diffed.Problem);
            Assert.That(diffed.Page.GetProperty("total").GetInt32(), Is.EqualTo(1));
            Assert.That(TheOnlyDifferenceIn(diffed.Page).GetProperty("store").GetString(), Is.EqualTo(TheLedger));
            Assert.That(
                TheOnlyDifferenceIn(diffed.Page).GetProperty("field").GetInt32(),
                Is.EqualTo(DesyncDemoModule.LedgerColumn));
            Assert.That(
                TheOnlyDifferenceIn(diffed.Page).GetProperty("second").GetInt64()
                    - TheOnlyDifferenceIn(diffed.Page).GetProperty("first").GetInt64(),
                Is.EqualTo(DesyncDemoModule.PlantedAmount));
            Assert.That(
                diffed.Page.GetRawText(),
                Is.EqualTo(ThePageOf(ledgerPlant.Report).GetRawText()),
                "the worlds bisect wrote hold the difference bisect itself reported");
        });
    }

    /// <summary>The entity a stock plant moves, as a difference names it: its index and its generation.</summary>
    private static string TheEntityPlantedIn =>
        FormattableString.Invariant($"{DesyncDemoModule.PlantedEntity}#");

    private static long? TheTickOf(JsonElement report) =>
        report.GetProperty("tick") is { ValueKind: not JsonValueKind.Null } tick ? tick.GetInt64() : null;

    /// <summary>The page of differences a bisect report carries inside it, which is a diff's whole answer.</summary>
    private static JsonElement ThePageOf(JsonElement report) => report.GetProperty("differences");

    private static string[] TheStoresOf(JsonElement report) =>
        [.. report.GetProperty("stores").EnumerateArray().Select(store => store.GetString() ?? string.Empty)];

    private static JsonElement TheOnlyDifferenceIn(JsonElement page) =>
        page.GetProperty("differences").EnumerateArray().Single();

    // The folder a run of the shipped scenario recorded itself into, which is what a player would send in.
    private string TheRunOf(string file)
    {
        var code = TheBinary(
            [
                "run",
                Path.Combine(AppContext.BaseDirectory, "scenarios", file),
                "--runs",
                _runs.Path,
                "--threads",
                OneThread,
                "--json",
            ],
            out var output,
            out var problem);
        Assert.That((code, problem), Is.EqualTo((Ok, string.Empty)), $"econ run of {file}");
        return JsonDocument.Parse(output).RootElement.GetProperty("folder").GetString()!;
    }

    private static (int Code, JsonElement Report, string Problem) TheBisectOf(
        string first, string second, string? snapshotsInto)
    {
        string[] where = snapshotsInto is null ? [] : ["--snapshots", snapshotsInto];
        var code = TheBinary(
            ["bisect", first, second, .. where, "--threads", OneThread, "--json"], out var output, out var problem);
        return (code, JsonDocument.Parse(output).RootElement, problem);
    }

    private static (int Code, JsonElement Page, string Problem) TheDiffOf(JsonElement snapshots)
    {
        var first = snapshots.GetProperty("first").GetString()!;
        var second = snapshots.GetProperty("second").GetString()!;
        var code = TheBinary(["diff", first, second, "--json"], out var output, out var problem);
        return (code, JsonDocument.Parse(output).RootElement, problem);
    }

    private static int TheBinary(string[] arguments, out string output, out string problem)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(
            arguments,
            written,
            problems,
            new FakeClock(Now),
            ModuleCatalog.OfTheEngine);
        output = written.ToString();
        problem = problems.ToString();
        return code;
    }
}
