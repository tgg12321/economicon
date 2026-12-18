// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a run's report says about the content its ticks ran on: a host that swapped in new content while the
/// world ticked leaves the tick it was applied at and the fingerprint of the content in use since in the
/// report, so a reader of the run knows which content the ticks after that one were run on
/// (work/m3-hot-reload/goal.md).
/// </summary>
public class RunReportReloadTests
{
    private const int OneThread = 1;

    // The hexadecimal digits a 64-bit fingerprint is written in, as every other 64-bit value of a report is.
    private const string SixteenHexDigits = "x16";

    // A scenario the report's head needs; no world of these tests is run from it.
    private const string DiagLoad = """
        {
          "formatVersion": 2,
          "name": "test:diag-load",
          "modules": [{ "id": "diag:load", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 2
        }
        """;

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private static readonly NamespacedId ReloadType = new(ContentReloads.CommandType);

    private FakeClock _clock = null!;
    private JsonLinesLog _log = null!;
    private RunsFolder _runs = null!;
    private ScenarioFolder _scenarios = null!;

    [SetUp]
    public void MakeTheFolders()
    {
        _clock = new FakeClock(Now);
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        _runs = RunsFolder.Create();
        _scenarios = ScenarioFolder.Create();
    }

    [TearDown]
    public void RemoveTheFolders()
    {
        _log.Dispose();
        _runs.Dispose();
        _scenarios.Dispose();
    }

    [Test]
    public void Reloads_OfAWorldAHostSwappedTheContentOf_NamesTheTickAndTheFingerprintNowInUse()
    {
        var world = TheWorld();
        var fingerprint = ContentFingerprint.OfNoPacks([new DiagModule()]);
        var staged = world.StageReload(DefDatabase.None(), fingerprint);

        // The tick before carries no reload; the next one applies the staged candidate.
        world.Advance();
        world.Submit(ReloadType, playerSlot: 0, targetTick: world.Tick, sequence: 0, staged, ContentReload.Write);
        world.Advance();

        var reloads = TheReportOf(world).GetProperty("reloads");

        Assert.Multiple(() =>
        {
            Assert.That(reloads.GetProperty("applied").GetInt64(), Is.EqualTo(1));
            Assert.That(reloads.GetProperty("last").GetProperty("tick").GetInt64(), Is.EqualTo(1));
            Assert.That(reloads.GetProperty("last").GetProperty("number").GetInt64(), Is.EqualTo(1));
            Assert.That(
                reloads.GetProperty("last").GetProperty("fingerprint").GetString(),
                Is.EqualTo(fingerprint.Value.ToString(SixteenHexDigits, CultureInfo.InvariantCulture)));
        });
    }

    [Test]
    public void Reloads_OfAWorldOnTheContentItWasBuiltFrom_SaysNoneWasApplied()
    {
        var world = TheWorld();
        world.Advance();

        var reloads = TheReportOf(world).GetProperty("reloads");

        Assert.Multiple(() =>
        {
            Assert.That(reloads.GetProperty("applied").GetInt64(), Is.Zero);
            Assert.That(reloads.GetProperty("last").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    private World TheWorld() => DiagWorld.Of(
        [new DiagModule()], _clock, new Profiler(_clock, capacity: 4), new MetricSampler(capacity: 8), _log);

    // A report of nothing but its head and the reloads of this world, which is what these tests read.
    private JsonElement TheReportOf(World world)
    {
        var scenario = ScenarioFile.ReadFrom(_scenarios.Write(DiagLoad));
        var folder = RunFolder.New(_runs.Path, _clock);
        using var into = new MemoryStream();
        using (var report = RunReport.Opened(
            into, scenario, folder, writesTrace: false, keepsSnapshot: false, OneThread))
        {
            report.EndTheHashTrail();
            report.Reloads(world);
            report.Close();
        }

        return JsonDocument.Parse(into.ToArray()).RootElement;
    }
}
