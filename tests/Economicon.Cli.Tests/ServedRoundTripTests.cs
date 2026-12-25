// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a client waits for when it asks a served world to step: the whole round trip over the connection
/// file's pipe, and what is left of it once the tick the request ran is taken out. A tool that drives a
/// world one tick at a time is only usable while that wait stays short.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures a wait, and a wait is only the control
// path's where no other fixture is competing for the machine. Beside the rest of this assembly the same
// measurement read 394,800 ns here against 206,168 ns alone, and on a three-core macOS runner 10,590,848 ns
// against 101,792 ns (work/m2-control-api/progress.md, T14).
[NonParallelizable]
public class ServedRoundTripTests
{
    private const int Ok = 0;

    // The world is small and nothing here splits its work: the thread that answers the request runs the tick.
    private const string OneThread = "1";

    // What the goal asks of the wait a client has for a step, once the tick itself is taken out of it.
    private const long BudgetNanoseconds = 5_000_000;

    // Enough requests that the median is the usual request and not one of them, as the goal names.
    private const int RequestsMeasured = 1_000;

    // The requests are judged this many at a time, by the quietest stretch of them: programs beside this one
    // held a whole run's median to 8.9 ms on a three-core macOS runner (run 51829498134), where a control path
    // that is slow is slow in every stretch.
    private const int RequestsInAStretch = 100;

    // Requests that are not counted: the first ones through a path pay for its jit and for the pipe's first
    // buffers, which a client that keeps a connection open pays once and never again.
    private const int RequestsWarmedUp = 100;

    private static readonly DateTimeOffset Now = new(2026, 12, 15, 18, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;

    [SetUp]
    public void MakeTheRunsFolder() => _runs = RunsFolder.Create();

    [TearDown]
    public void RemoveTheRunsFolder() => _runs.Dispose();

    // The clock covers one request from the byte that leaves the client to the last byte of its answer, so
    // it holds the framing on both sides, the pipe, the host's queue and the tick. The tick is taken out
    // with the host's own measurement of it: the run's report gives what a whole tick cost over the same
    // requests, so what is left is the control path and nothing else.
    [Test]
    [Category("Slow")]
    public void Step_OverAThousandRequests_WaitsNoLongerThanTheBudgetOnceItsTickIsTakenOut()
    {
        using var scenarios = ScenarioFolder.Create();
        using var serving = StartServing(scenarios.Write(TheModsWorld));
        var roundTrips = new TickTimes();
        var quietestMedian = long.MaxValue;

        using (var client = ControlCaller.ConnectTo(serving.Folder))
        {
            Step(client, RequestsWarmedUp, into: null);
            for (var asked = 0; asked < RequestsMeasured; asked += RequestsInAStretch)
            {
                var stretch = new TickTimes();
                Step(client, RequestsInAStretch, into: roundTrips, andInto: stretch);
                quietestMedian = Math.Min(quietestMedian, stretch.AtPercent(50));
            }
        }

        var exitCode = StopAndWaitFor(serving);
        var ticks = TheTickTimesIn(serving.Folder);
        var waitedForTheControlPath = quietestMedian - ticks.MedianNanoseconds;
        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"""
            round trip: median {roundTrips.AtPercent(50)} ns, 99th {roundTrips.AtPercent(99)} ns, maximum {roundTrips.MaximumNanoseconds} ns, over {roundTrips.Count} requests
            tick:       median {ticks.MedianNanoseconds} ns, 99th {ticks.Percentile99Nanoseconds} ns, maximum {ticks.MaximumNanoseconds} ns, over {ticks.Ticks} ticks
            control path, median of the quietest {RequestsInAStretch} round trips less the median tick: {waitedForTheControlPath} ns
            """));

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), serving.Problems);
            Assert.That(roundTrips.Count, Is.EqualTo(RequestsMeasured));
            Assert.That(ticks.Ticks, Is.EqualTo(RequestsWarmedUp + RequestsMeasured));
            Assert.That(waitedForTheControlPath, Is.LessThanOrEqualTo(BudgetNanoseconds));
        });
    }

    // Send and receive apart, with the clock around the pair, so what is timed is the wait a client has and
    // no part of building the request or reading its answer is left out of it.
    private static void Step(ControlClient client, int requests, TickTimes? into, TickTimes? andInto = null)
    {
        var frequency = TimeProvider.System.TimestampFrequency;
        for (var request = 0; request < requests; request++)
        {
            var started = TimeProvider.System.GetTimestamp();
            client.Send(ServedMethods.Step.Name, id: request + 1);
            var answer = client.Receive();
            var took = ScenarioMeasurement.Nanoseconds(TimeProvider.System.GetTimestamp() - started, frequency);
            into?.Add(took);
            andInto?.Add(took);
            Assert.That(answer, Does.Contain("\"tick\""), answer);
        }
    }

    // The mod's desk and nothing else, so a tick is as cheap as a tick of this engine gets and the control
    // path is the greater part of what a client waits for. It hashes at the default interval, as a world
    // being driven by a tool does.
    private static string TheModsWorld =>
        string.Create(
            CultureInfo.InvariantCulture,
            $$"""
            {
              "formatVersion": 2,
              "name": "testmod:served-round-trip",
              "modules": [{ "id": "testmod:dispatch-desk", "version": "1.0.0" }],
              "seed": 7,
              "ticks": {{RequestsWarmedUp + RequestsMeasured}}
            }
            """);

    private static ReportedTimes TheTickTimesIn(string folder)
    {
        using var report = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, RunFiles.Report)));
        var times = report.RootElement.GetProperty("tickTimes");
        return new ReportedTimes(
            times.GetProperty("ticks").GetInt64(),
            times.GetProperty("medianNanoseconds").GetInt64(),
            times.GetProperty("percentile99Nanoseconds").GetInt64(),
            times.GetProperty("maximumNanoseconds").GetInt64());
    }

    private int StopAndWaitFor(Serving serving)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var stopped = Program.Run(
            ["call", "host:stop", "--runs", _runs.Path], written, problems, new FakeClock(Now), TheMod);
        Assert.That(stopped, Is.EqualTo(Ok), problems.ToString());
        return serving.WaitForItToEnd();
    }

    // The serve is given the machine's clock, not a standing one: the tick times its report holds are what
    // this measurement takes the tick out by.
    private Serving StartServing(string scenario) => Serving.Start(
        ["serve", scenario, "--runs", _runs.Path, "--threads", OneThread],
        _runs,
        TimeProvider.System,
        TheMod);

    private static ModuleCatalog TheMod => new(() => new DispatchModule());

    private sealed record ReportedTimes(
        long Ticks, long MedianNanoseconds, long Percentile99Nanoseconds, long MaximumNanoseconds);
}
