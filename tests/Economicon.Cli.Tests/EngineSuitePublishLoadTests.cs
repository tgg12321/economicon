// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The suite's publication pair: the world of 100,000 places nobody watches and the same world with a view
/// subscribed and a reader thread beside it, and what the report says about the copy
/// (work/m4-publication/goal.md, *Done when*, item 7). Apart from <c>EngineSuiteTests</c>, which holds the
/// rest of the suite's, so neither file outgrows the length the guard scan allows.
/// </summary>
public class EngineSuitePublishLoadTests
{
    private const string PublishLoad = EngineSuite.PublishLoadName;
    private const string PublishLoadNoView = EngineSuite.PublishLoadNoViewName;

    // The sizes and the budget the scenario file states, read here so a change to either shows.
    private const int WarmUpTicks = 300;
    private const int MeasuredTicks = 1_001;

    // What a row of the reader's own type costs: an entity and two places, with no padding.
    private const int RowBytes = 16;

    [Test]
    public void Scenarios_TheEnginesSuite_HoldThePublicationPairAtCoreLoadsEntityShape()
    {
        using var engine = new EngineSuite();

        var watched = Named(engine.Scenarios(), PublishLoad);
        var unwatched = Named(engine.Scenarios(), PublishLoadNoView);

        Assert.Multiple(() =>
        {
            // The same world over the same ticks, so the difference between the two medians is the copy and
            // the hand-over and nothing else.
            Assert.That((watched.WarmUpTicks, watched.MeasuredTicks), Is.EqualTo((WarmUpTicks, MeasuredTicks)));
            Assert.That(
                (unwatched.WarmUpTicks, unwatched.MeasuredTicks),
                Is.EqualTo((watched.WarmUpTicks, watched.MeasuredTicks)));
            Assert.That(PublishLoadModule.ScenarioEntities, Is.EqualTo(100_000));
            Assert.That(PublishLoadModule.ScenarioChurnPerTick, Is.EqualTo(1_000));
            Assert.That(PublishLoadModule.Archetypes, Is.EqualTo(4));

            // What the copy costs on the owner's PC, as what the watched pass's median may add over the
            // unwatched one's: the budget is about the Publish copy and not about the whole tick. The
            // millisecond the owner's answer to Q3 re-set it to (work/m2-tooling-acceptance/questions.md);
            // the epic's provisional half-millisecond was never measured on this machine.
            Assert.That(
                watched.AddedCostLimit,
                Is.EqualTo(new AddedCostLimit(PublishLoadNoView, TimeSpan.FromMilliseconds(1))));
            Assert.That(unwatched.AddedCostLimit, Is.Null);

            // Neither may allocate a byte, which is the bench's own rule and the goal's item 7.
            Assert.That(watched.BytesAllowedPerTick, Is.Zero);
            Assert.That(watched.MayAllocate, Is.False);
        });
    }

    [Test]
    public void Publications_BeforeAPassHasRun_AreNoTicksAndNoPublications()
    {
        using var engine = new EngineSuite();

        var publications = Named(engine.Scenarios(), PublishLoad).Publications?.Invoke();

        Assert.That(publications, Is.Not.Null);
        Assert.That(publications!.CopyNanoseconds.Length, Is.Zero);
        Assert.That(publications.Copied, Is.Zero);
        Assert.That(publications.SimWaits, Is.Zero);
        Assert.That(publications.ReaderWaits, Is.Zero);
    }

    [Test]
    public void Write_AColumnOfCounts_IsRefusedBecauseThePlacesAreFixedPoint()
    {
        var writer = new PublishLoadPlaceWriter();
        var rows = new PublishLoadPlace[1];

        var failure = Assert.Throws<NotSupportedException>(
            () => writer.Write(column: 0, new long[1], rows));

        Assert.That(failure.Message, Does.Contain("counts"));
    }

    [Test]
    public void Write_AColumnOfPlaces_ConvertsEachToTheFloatingPointARowHolds()
    {
        var writer = new PublishLoadPlaceWriter();
        var rows = new PublishLoadPlace[2];

        writer.Write(PublishLoadModule.EastColumn, [Fixed64.One, -Fixed64.One], rows);
        writer.Write(PublishLoadModule.NorthColumn, [-Fixed64.One, Fixed64.One], rows);

        Assert.That((rows[0].East, rows[0].North), Is.EqualTo((1f, -1f)));
        Assert.That((rows[1].East, rows[1].North), Is.EqualTo((-1f, 1f)));
    }

    // One real pass of the pair, which is how the allowance is read and the only way the numbers the goal
    // asks for can be seen: the watched pass's report carries the copy's three times, the rows and bytes a
    // tick, the publications copied and both wait counts, and not one byte was allocated on the sim thread.
    // Slow: two full-size worlds of 1,401 ticks each.
    [Test]
    [Category("Slow")]
    public void BenchJson_ThePublicationPair_CarriesTheCopysTimesItsRowsAndBytesAndBothWaitCounts()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath("baselines.jsonl");
        var baselines = BaselineFile.ReadFrom(path);
        baselines.Record(TestBench.Machine, PublishLoadNoView, new ScenarioBaseline(0, 0, 0));
        baselines.Record(TestBench.Machine, PublishLoad, new ScenarioBaseline(0, 0, 0));
        using var engine = new EngineSuite();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var scenarios = engine.Scenarios();

        Program.Run(
            ["bench", "engine", "--json", "--baselines", path],
            output,
            error,
            new StandingClock(),
            TestBench.Host,
            [Named(scenarios, PublishLoadNoView), Named(scenarios, PublishLoad)]);

        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var watched = report.RootElement.GetProperty("scenarios")[1];
        var publications = watched.GetProperty("publications");

        Assert.Multiple(() =>
        {
            Assert.That(watched.GetProperty("scenario").GetString(), Is.EqualTo(PublishLoad));

            // One publication copied, every entity of the world on a row of it, and both halves of every
            // row's bytes - this tick's place and the tick before's.
            Assert.That(publications.GetProperty("copied").GetInt32(), Is.EqualTo(1));
            Assert.That(
                publications.GetProperty("rowsPerTick").GetInt64(),
                Is.EqualTo(PublishLoadModule.ScenarioEntities));
            Assert.That(
                publications.GetProperty("bytesPerTick").GetInt64(),
                Is.EqualTo((long)PublishLoadModule.ScenarioEntities * RowBytes * 2));

            // The frame's promise, in both directions, over the whole run.
            Assert.That(publications.GetProperty("simWaits").GetInt64(), Is.Zero);
            Assert.That(publications.GetProperty("readerWaits").GetInt64(), Is.Zero);

            // The copy's own three times, in report fields of its own. A clock that stands still gives them
            // all as 0, which is what the rig measures on; the owner's PC is where the real numbers come
            // from (work/m4-publication/progress.md, T8).
            Assert.That(publications.TryGetProperty("medianNanoseconds", out _), Is.True);
            Assert.That(publications.TryGetProperty("percentile99Nanoseconds", out _), Is.True);
            Assert.That(publications.TryGetProperty("maximumNanoseconds", out _), Is.True);

            // Nothing allocated on the sim thread over the measured ticks, which is the goal's own item 7.
            Assert.That(watched.GetProperty("allocatedBytes").GetInt64(), Is.Zero);

            // The reader really was taking from another thread throughout, and the world ended at the size
            // it churns at.
            Assert.That(watched.GetProperty("counts").GetProperty("readerTakeCount").GetInt64(), Is.Positive);
            Assert.That(
                watched.GetProperty("counts").GetProperty("liveEntityCount").GetInt64(),
                Is.EqualTo(PublishLoadModule.ScenarioEntities));
        });

        // And the pass nobody watches copied nothing, which is what makes the pair a measurement of the copy.
        var unwatched = report.RootElement.GetProperty("scenarios")[0];
        Assert.That(unwatched.GetProperty("publications").GetProperty("copied").GetInt32(), Is.Zero);
        Assert.That(unwatched.GetProperty("publications").GetProperty("rowsPerTick").GetInt64(), Is.Zero);
    }

    private static BenchmarkScenario Named(BenchmarkScenario[] scenarios, string name) =>
        scenarios.Single(scenario => string.Equals(scenario.Name, name, StringComparison.Ordinal));
}
