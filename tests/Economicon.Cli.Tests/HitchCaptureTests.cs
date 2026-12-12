// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a run leaves behind about a tick that went over its hitch budget: the tick, how long it took and
/// the profiler zones that were open in it, so the cause of a slow tick is in the report instead of guessed
/// (design section 9). Ticks under the budget leave nothing, the hitches kept in full are limited and the
/// rest are counted, and the writer never holds more than a fixed number of bytes however many there are.
/// </summary>
public class HitchCaptureTests
{
    private const int Ok = 0;

    // No scenario here splits its work, so each run is given the one thread that calls it rather than a pool
    // of the machine's cores.
    private const string OneThread = "1";

    // Over the 13,900 microsecond default budget, and well over it: a tick of this is a hitch whatever the
    // few microseconds the clock spends on the run's own readings add.
    private const int OverTheBudget = 20_000;

    // Under the default budget by as much: a tick of this is no hitch.
    private const int UnderTheBudget = 1_000;

    // Still under the default budget, but over half of it: a tick of this is no hitch either, and a check
    // that compared against any smaller share of the budget would make one of it.
    private const int UnderTheBudgetButOverItsHalf = 13_000;

    /// <summary>The budget a scenario that says nothing about it is run with (design section 9's hitch line).</summary>
    private const int DefaultBudget = 13_900;

    /// <summary>How many hitches a report holds in full where the scenario says nothing about it.</summary>
    private const int DefaultLimit = 64;

    // The two zone names a captured tick of the slow module holds, oldest first as a ring is read: the
    // system's own zone closes inside the one the world opens around the system.
    // The engine's command step closes its zone before any module's system runs; the module's own zone closes
    // inside the one the world opens around its system.
    private static readonly string[] TheSlowTicksZones =
        [DiagWorld.CommandStep, SlowTickModule.ZoneName, SlowTickModule.SystemId];

    // The files a run that captured hitches leaves: the file the hitches were written to while it ran is
    // spliced into the report and gone with it, and the run's command log stays.
    private static readonly string[] TheReportTheLogAndTheCommands =
        ["commands.ecmd", "log.jsonl", "replay.erpl", "report.json"];

    private static readonly string[] CaptureNoHitches = ["--no-hitches"];

    private static readonly string[] CaptureHitches = ["--hitches"];

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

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
    /// The tick a test clock made slower than the budget, with its duration and its zones: the system's own
    /// zone and the one the world opens around each system, each with where in the tick it started and how
    /// long it took.
    /// </summary>
    [Test]
    public void Report_OfATickTheClockMadeSlowerThanTheBudget_HoldsItWithItsDurationAndItsZones()
    {
        const int SlowTick = 2;

        var exitCode = RunSlowTicks(ticks: 4, out _, out var error, TicksWhereOnly(SlowTick, of: 4));

        var hitches = TheHitches();
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(hitches, Has.Length.EqualTo(1));
            Assert.That(hitches[0].GetProperty("tick").GetInt64(), Is.EqualTo(SlowTick));
            Assert.That(
                hitches[0].GetProperty("durationNanoseconds").GetInt64(),
                Is.GreaterThanOrEqualTo(OverTheBudget * 1_000L));
            Assert.That(ZoneNamesOf(hitches[0]), Is.EqualTo(TheSlowTicksZones));
            Assert.That(
                hitches[0].GetProperty("zones").EnumerateArray()
                    .Select(zone => zone.GetProperty("durationNanoseconds").GetInt64()),
                Has.All.GreaterThanOrEqualTo(0));
            Assert.That(hitches[0].GetProperty("zonesLost").GetInt32(), Is.Zero);
        });
    }

    [Test]
    public void Report_OfARunWhoseEveryTickStayedUnderTheBudget_HoldsNoHitchAtAll()
    {
        RunSlowTicks(ticks: 4, out _, out _, [UnderTheBudget]);

        Assert.Multiple(() =>
        {
            Assert.That(TheHitches(), Is.Empty);
            Assert.That(TheCapture().GetProperty("total").GetInt32(), Is.Zero);
            Assert.That(TheCapture().GetProperty("captured").GetInt32(), Is.Zero);
        });
    }

    // A hitch is a tick over the whole budget, not over a share of it: the one number the scenario and the
    // verb set is the one the check uses.
    [Test]
    public void Report_OfATickOverHalfTheBudgetButStillUnderIt_HoldsNoHitchAtAll()
    {
        RunSlowTicks(ticks: 4, out _, out _, [UnderTheBudgetButOverItsHalf]);

        Assert.Multiple(() =>
        {
            Assert.That(TheHitches(), Is.Empty);
            Assert.That(TheCapture().GetProperty("total").GetInt32(), Is.Zero);
        });
    }

    // The budget and the limit are the scenario's to set, so a mod's own scenario tunes them (goal.md,
    // Moddability): the report says which numbers were in force.
    [Test]
    public void Report_OfARunWhoseScenarioSetTheBudget_SaysThatBudgetAndCountsTheTicksOverIt()
    {
        const int Budget = 500;

        RunSlowTicks(ticks: 4, out _, out _, [UnderTheBudget], budgetMicroseconds: Budget);

        Assert.Multiple(() =>
        {
            Assert.That(TheCapture().GetProperty("budgetMicroseconds").GetInt32(), Is.EqualTo(Budget));
            Assert.That(TheCapture().GetProperty("total").GetInt32(), Is.EqualTo(4));
            Assert.That(TheHitches(), Has.Length.EqualTo(4));
        });
    }

    /// <summary>
    /// Past the limit a hitch is only counted: the report holds the limit's worth in full, in the order the
    /// ticks came, and says how many there were in all.
    /// </summary>
    // A limit of none is the format's own boundary: every hitch is then only counted.
    [TestCase(3)]
    [TestCase(0)]
    public void Report_OfARunWithMoreHitchesThanTheLimit_HoldsTheLimitInFullAndCountsThemAll(int limit)
    {
        const int Ticks = 8;

        RunSlowTicks(Ticks, out _, out _, [OverTheBudget], hitchLimit: limit);

        var hitches = TheHitches();
        Assert.Multiple(() =>
        {
            Assert.That(TheCapture().GetProperty("limit").GetInt32(), Is.EqualTo(limit));
            Assert.That(TheCapture().GetProperty("captured").GetInt32(), Is.EqualTo(limit));
            Assert.That(TheCapture().GetProperty("total").GetInt32(), Is.EqualTo(Ticks));
            Assert.That(hitches, Has.Length.EqualTo(limit));
            Assert.That(
                hitches.Select(hitch => hitch.GetProperty("tick").GetInt64()),
                Is.EqualTo(Enumerable.Range(0, limit).Select(tick => (long)tick)),
                "the earliest hitches, in the order the ticks came");
        });
    }

    // Hitch capture is on in a development run, as the store access check is, and the verb turns it off for a
    // run whose numbers are being measured.
    [Test]
    public void Report_OfARunToldToCaptureNoHitches_HasNoCaptureAtAllThoughTheTicksWentOverTheBudget()
    {
        RunSlowTicks(ticks: 4, out _, out _, [OverTheBudget], options: CaptureNoHitches);

        Assert.Multiple(() =>
        {
            Assert.That(TheReport().GetProperty("hitchCapture").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(TheHitches(), Is.Empty);
        });
    }

    [Test]
    public void Report_OfARunToldToCaptureHitches_CapturesThemAsADefaultRunDoes()
    {
        RunSlowTicks(ticks: 4, out _, out _, [OverTheBudget], options: CaptureHitches);

        Assert.That(TheHitches(), Has.Length.EqualTo(4));
    }

    // The hitches are written to a file of their own while the run runs and spliced into the report when it
    // ends, so the report is one whole JSON document and the run folder holds only the files the format names.
    [Test]
    public void Run_ThatCapturedHitches_LeavesTheReportWholeAndNoFileBesidesTheFormatsOwn()
    {
        RunSlowTicks(ticks: 4, out _, out _, [OverTheBudget]);

        Assert.Multiple(() =>
        {
            Assert.That(FilesOfTheRun(), Is.EqualTo(TheReportTheLogAndTheCommands));
            Assert.That(() => TheReport(), Throws.Nothing);
            Assert.That(TheHitches(), Has.Length.EqualTo(4));
        });
    }

    /// <summary>
    /// A world whose system splits its work keeps a ring for every thread the run was given, not for as
    /// many as the machine would have chosen: a run told to use more than that would otherwise fail the
    /// moment a chunk on one of the extra threads opened a zone.
    /// </summary>
    [Test]
    public void Report_OfARunOfMoreThreadsThanTheMachinesDefault_HoldsTheZonesOfTheChunksOnEveryThread()
    {
        const int Ticks = 2;
        var threads = JobThreads.Default + 1;
        var path = _scenarios.Write(ScenarioOfChunkedTicks(Ticks));
        using var written = new StringWriter();
        using var problems = new StringWriter();

        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", threads.ToString(CultureInfo.InvariantCulture)],
            written, problems, TimeProvider.System, new ModuleCatalog(() => new ChunkedZoneModule()));

        var hitches = TheHitches();
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, problems.ToString()), Is.EqualTo((Ok, string.Empty)));
            Assert.That(TheCapture().GetProperty("total").GetInt32(), Is.EqualTo(Ticks));
            Assert.That(hitches, Has.Length.EqualTo(Ticks));
            Assert.That(ZoneNamesOf(hitches[0]), Does.Contain(ChunkedZoneModule.ZoneName));
            Assert.That(
                hitches[0].GetProperty("zones").EnumerateArray().Select(zone => zone.GetProperty("thread").GetInt32()),
                Is.All.InRange(0, threads - 1));
        });
    }

    /// <summary>
    /// A tick that closed more zones than its thread's ring holds keeps the latest and says how many went,
    /// so a report never claims a captured tick's zones are all of them.
    /// </summary>
    [Test]
    public void Hitches_OfATickWhoseZonesDidNotFitTheProfilersRing_SayHowManyWereLost()
    {
        const int Capacity = 2;
        const int ZonesClosed = 5;
        string[] theLatestTwo = ["zone3", "zone4"];
        var time = new FakeClock(Now);
        var profiler = new Profiler(time, Capacity, threadCount: 1) { Capturing = true };
        using var written = new MemoryStream();
        using var capture = new HitchCapture(written, profiler, budgetMicroseconds: 1, limit: 4);

        for (var zone = 0; zone < ZonesClosed; zone++)
        {
            profiler.OpenZone(FormattableString.Invariant($"zone{zone}")).Dispose();
        }

        capture.TickClosed(tick: 0, startedTimestamp: 0, nanoseconds: 2_000);

        var hitch = TheOneHitchOf(capture);
        Assert.Multiple(() =>
        {
            Assert.That(hitch.GetProperty("zonesLost").GetInt32(), Is.EqualTo(ZonesClosed - Capacity));
            Assert.That(ZoneNamesOf(hitch), Is.EqualTo(theLatestTwo));
        });
    }

    /// <summary>
    /// The bound the report writer holds itself to (goal.md, Hitch capture): with the limit at ten thousand,
    /// a run that captures ten thousand hitches never has more bytes waiting than a run that captures a
    /// hundred, because each goes onto the file as it is written.
    /// </summary>
    [Test]
    public void MostBytesBuffered_OfARunOfTenThousandHitches_IsNoMoreThanOfARunOfAHundred()
    {
        // Enough for the one entry that reaches the writer's flush bound, which is 4,096 bytes: a hitch of
        // this run's three zones is a few hundred.
        const long Bound = 8 * 1024;

        var hundred = BytesBufferedBy(hitches: 100);
        var tenThousand = BytesBufferedBy(hitches: 10_000);

        Assert.Multiple(() =>
        {
            Assert.That(hundred, Is.LessThanOrEqualTo(Bound));
            Assert.That(tenThousand, Is.LessThanOrEqualTo(Bound));
        });
    }

    private static string[] ZoneNamesOf(JsonElement hitch) =>
    [
        .. hitch.GetProperty("zones").EnumerateArray().Select(zone => zone.GetProperty("name").GetString()!),
    ];

    private static JsonElement TheOneHitchOf(HitchCapture capture)
    {
        using var spliced = new MemoryStream();
        spliced.Write("["u8);
        capture.CopyTheHitchesOnto(spliced);
        spliced.Write("]"u8);
        return JsonDocument.Parse(spliced.ToArray()).RootElement[0];
    }

    // Every tick slow but one scenario setting apart: the hitches a run of this many ticks captures are as
    // many, so what is measured is the bytes and not how many hitches there were.
    private static long BytesBufferedBy(int hitches)
    {
        using var runs = RunsFolder.Create();
        using var scenarios = ScenarioFolder.Create();
        var scenario = ScenarioFile.ReadFrom(scenarios.Write(
            ScenarioOfSlowTicks(hitches, DefaultBudget, hitchLimit: 10_000)));
        var clock = new FakeClock(Now);
        using var jobs = new JobScheduler(threadCount: 1);
        using var run = ScenarioRun.Start(
            scenario, CatalogOfSlowTicks(clock, OverTheBudget).Build(scenario),
            RunFolder.New(runs.Path, clock), clock, jobs, writesTrace: false, capturesHitches: true);

        for (var tick = 0; tick < hitches; tick++)
        {
            run.AdvanceTick();
        }

        run.Finish();
        return run.MostBytesBuffered;
    }

    private static ModuleCatalog CatalogOfSlowTicks(FakeClock clock, params long[] microsecondsByTick) =>
        new(() => new SlowTickModule(clock, microsecondsByTick));

    // The microseconds of each tick of a run of this many, where only one of them is over the budget.
    private static long[] TicksWhereOnly(int slowTick, int of)
    {
        var microseconds = new long[of];
        Array.Fill(microseconds, UnderTheBudget);
        microseconds[slowTick] = OverTheBudget;
        return microseconds;
    }

    private static string ScenarioOfSlowTicks(int ticks, int budgetMicroseconds, int hitchLimit) =>
        $$"""
        {
          "formatVersion": 2,
          "name": "test:slow-ticks",
          "modules": [{ "id": "{{SlowTickModule.Named}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": {{ticks}},
          "settings": {
            "checkpointInterval": 2,
            "hitchBudgetMicroseconds": {{budgetMicroseconds}},
            "hitchLimit": {{hitchLimit}}
          }
        }
        """;

    // Every tick a hitch, with no clock to stand in: a budget of one microsecond is under what any real tick
    // of chunked work takes, so the hitch is the tick itself and not a number a test moved.
    private static string ScenarioOfChunkedTicks(int ticks) =>
        $$"""
        {
          "formatVersion": 2,
          "name": "test:chunked-ticks",
          "modules": [{ "id": "{{ChunkedZoneModule.Named}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": {{ticks}},
          "settings": { "checkpointInterval": 1, "hitchBudgetMicroseconds": 1 }
        }
        """;

    private int RunSlowTicks(
        int ticks, out string output, out string error, long[] microsecondsByTick,
        int budgetMicroseconds = DefaultBudget, int hitchLimit = DefaultLimit, string[]? options = null)
    {
        var path = _scenarios.Write(ScenarioOfSlowTicks(ticks, budgetMicroseconds, hitchLimit));
        var clock = new FakeClock(Now);
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", OneThread, .. options ?? []],
            written, problems, clock, CatalogOfSlowTicks(clock, microsecondsByTick));
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private string[] FilesOfTheRun() =>
        [.. Directory.GetFiles(_runs.Runs()[0]).Select(Path.GetFileName).Order(StringComparer.Ordinal)!];

    private JsonElement TheReport() =>
        JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_runs.Runs()[0], "report.json"))).RootElement;

    private JsonElement TheCapture() => TheReport().GetProperty("hitchCapture");

    private JsonElement[] TheHitches() => [.. TheReport().GetProperty("hitches").EnumerateArray()];
}
