// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Persistence.Tests;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a tool prints of decimal state, live and from a snapshot: the shortest text that reads back to the
/// bits a store holds, with the infinities and a NaN as strings, because JSON has no number for them
/// (goal.md, "Seen and asserted on"). The module whose state this reads is the one the save tests drift,
/// so the values are the ones nothing may normalise.
/// </summary>
internal sealed class DecimalQueryTests
{
    private const int Ok = 0;

    // Nothing here splits its work, so the served world is given the one thread that calls it.
    private const string OneThread = "1";

    private const string TheDrift = "a:drift";
    private const int FewTicks = 2;

    // Both decimal columns of the drifting world, row by row: the two zeros keep their sign, the infinities
    // and the NaN are strings, and the smallest value of each width prints as the shortest text that reads
    // back to the same bits (0.000...1 would read back the same but is not the shortest).
    private const string TheReadings =
        """
        {"query":"a:drift","shape":"store","store":"a:drift","columns":["double","float"],"total":6,"from":0,"rows":[[0,0],[-0,-0],["Infinity","Infinity"],["-Infinity","-Infinity"],["NaN","NaN"],[5E-324,1E-45]],"next":null}
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    [Test]
    public void Query_OfAStoreOfDecimalNumbers_AnswersTheShortestTextThatReadsBackToItsBits()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheDriftingWorld));

        var ran = TheBinary(TheRunTo(FewTicks), out _, out var failed);
        var queried = TheBinary(TheQueryOf(TheDrift), out var live, out var refused);
        var exitCode = StopAndWaitFor(serving);

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo(Ok), failed);
            Assert.That(queried, Is.EqualTo(Ok), refused);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(TheStateIn(live).GetRawText(), Is.EqualTo(TheReadings));
        });
    }

    [Test]
    public void Inspect_OfASnapshotOfDecimalState_PrintsWhatTheLiveQueryPrinted()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheDriftingWorld));

        var ran = TheBinary(TheRunTo(FewTicks), out _, out var failed);
        var queried = TheBinary(TheQueryOf(TheDrift), out var live, out var refused);
        var snapshot = TheBinary(["call", "world:snapshot", "--runs", _runs.Path], out var taken, out var notTaken);
        var exitCode = StopAndWaitFor(serving);

        var path = TheResultIn(taken).GetProperty("path").GetString()!;
        var inspected = TheBinary(["inspect", path, TheDrift, "--json"], out var saved, out var unreadable);
        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo(Ok), failed);
            Assert.That(queried, Is.EqualTo(Ok), refused);
            Assert.That(snapshot, Is.EqualTo(Ok), notTaken);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(inspected, Is.EqualTo(Ok), unreadable);
            Assert.That(saved, Is.EqualTo(TheReadings + "\n"));
            Assert.That(saved, Is.EqualTo(TheStateIn(live).GetRawText() + "\n"));
        });
    }

    // The text a reader sees without --json comes from the same answer, so the digits in it are the same.
    [Test]
    public void Inspect_OfASnapshotOfDecimalStateAsText_PrintsTheSameDigits()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheDriftingWorld));

        var ran = TheBinary(TheRunTo(FewTicks), out _, out var failed);
        var snapshot = TheBinary(["call", "world:snapshot", "--runs", _runs.Path], out var taken, out var notTaken);
        var exitCode = StopAndWaitFor(serving);

        var path = TheResultIn(taken).GetProperty("path").GetString()!;
        var inspected = TheBinary(["inspect", path, TheDrift], out var printed, out var unreadable);
        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.EqualTo(Ok), failed);
            Assert.That(snapshot, Is.EqualTo(Ok), notTaken);
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(inspected, Is.EqualTo(Ok), unreadable);
            Assert.That(printed, Does.Contain("5E-324").And.Contain("1E-45"));
            Assert.That(printed, Does.Contain("NaN").And.Contain("-Infinity"));
        });
    }

    // The drifting world and nothing else: one table store of a wide and a narrow decimal column, whose rows
    // are the values a decimal store must keep as they lie, written again on every tick it runs.
    private static string TheDriftingWorld =>
        """
        {
          "formatVersion": 2,
          "name": "a:drifting-queries",
          "modules": [{ "id": "a:drift-module", "version": "1.0.0" }],
          "seed": 11,
          "ticks": 10,
          "settings": { "checkpointInterval": 5, "maximumEntities": 16 },
          "assertions": []
        }
        """;

    private string[] TheQueryOf(string query) => ["call", "world:query", "--query", query, "--runs", _runs.Path];

    private string[] TheRunTo(int tick) =>
        ["call", "world:run-to", "--tick", tick.ToString(CultureInfo.InvariantCulture), "--runs", _runs.Path];

    private static JsonElement TheStateIn(string response) => TheResultIn(response).GetProperty("state");

    private static JsonElement TheResultIn(string response)
    {
        using var answer = JsonDocument.Parse(response);
        return answer.RootElement.GetProperty("result").Clone();
    }

    private int StopAndWaitFor(Serving serving)
    {
        var stopped = TheBinary(["call", "host:stop", "--runs", _runs.Path], out _, out var error);
        Assert.That(stopped, Is.EqualTo(Ok), error);
        return serving.WaitForItToEnd();
    }

    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread],
        _runs,
        new FakeClock(Now),
        TheDriftingModules);

    private static int TheBinary(string[] args, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(args, written, problems, new FakeClock(Now), TheDriftingModules);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private static ModuleCatalog TheDriftingModules => new(() => new DriftModule());
}
