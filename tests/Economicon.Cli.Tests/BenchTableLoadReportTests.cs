// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What <c>econ bench engine --only engine:table-load --json</c> reports about a <c>table-load</c> pass, at a
/// size the fast tier can run: its three times, the bytes a frame, the rows the area shows, the rows a frame
/// laid out, the cell texts its frames read again, and what a frame that re-sorts the table cost beside one
/// that did not (goal.md, <c>Visibility</c>). The full-size pass is the suite's own scenario, which this one
/// is built through the very same factory as.
/// </summary>
// Apart from the fixtures that run in parallel: a measured pass reads its own byte count (TestBench).
[NonParallelizable]
public class BenchTableLoadReportTests
{
    private const string Scenario = "engine:table-load";
    private const string Suite = "engine";
    private const string FileName = "baselines.jsonl";

    // Design section 9: 0 a pass.
    private const int Ok = 0;

    // Enough frames that several of them sort and the rest do not, so the two costs can be told apart, and
    // few enough for the fast tier. The suite's own pass runs the goal's 10,000.
    private const int WarmUpFrames = 8;
    private const int MeasuredFrames = 24;
    private const int SortEveryFrames = 4;
    private const int SortingFrames = (WarmUpFrames + MeasuredFrames) / SortEveryFrames;

    // Wide enough that the pass is judged on nothing but its work: a frame here costs what the clock's own
    // readings make it, and no speed is claimed from this rig. What the shape is really held to is the
    // suite's budget, measured in Release.
    private static readonly TickBudget Budget = new(
        Median: TimeSpan.FromSeconds(1),
        Percentile99: TimeSpan.FromSeconds(1),
        Maximum: TimeSpan.FromSeconds(1));

    [Test]
    public void Bench_ATableLoadPass_ReportsItsTimesBytesAndWhatItsFramesLaidOut()
    {
        var (exitCode, output, error) = Measured();
        var scenario = ScenarioIn(output);
        var counts = scenario.GetProperty("counts");

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);
            Assert.That(error, Is.Empty);

            // The three times the report always carries, and no byte a frame: the shape is declared to allow
            // none, so a stray allocation would have failed the pass instead of being reported beside it.
            Assert.That(NumberIn(scenario, "medianNanoseconds"), Is.Positive);
            Assert.That(
                NumberIn(scenario, "percentile99Nanoseconds"),
                Is.GreaterThanOrEqualTo(NumberIn(scenario, "medianNanoseconds")));
            Assert.That(
                NumberIn(scenario, "maximumNanoseconds"),
                Is.GreaterThanOrEqualTo(NumberIn(scenario, "percentile99Nanoseconds")));
            Assert.That(NumberIn(scenario, "allocatedBytes"), Is.Zero);
            Assert.That(NumberIn(scenario, "bytesAllowed"), Is.Zero);

            // What the pass really ran: every frame of the two windows, a sort every fourth of them, and the
            // rows the area shows laid out, which a table may overshoot by the two rows of its edges.
            Assert.That(NumberIn(counts, "framesRun"), Is.EqualTo(WarmUpFrames + MeasuredFrames));
            Assert.That(NumberIn(counts, "sortsRun"), Is.EqualTo(SortingFrames));
            Assert.That(NumberIn(counts, "visibleRows"), Is.EqualTo(TableLoadSize.Full.VisibleRows));
            Assert.That(
                NumberIn(counts, "rowsLaidOut"),
                Is.InRange(TableLoadSize.Full.VisibleRows, TableLoadSize.Full.VisibleRows + 2));
            Assert.That(NumberIn(counts, "cellTextsRebuilt"), Is.Positive);

            // Only the table is laid out again a frame: the screen holding it has not moved since the first.
            Assert.That(NumberIn(counts, "widgetsLaidOutAgain"), Is.EqualTo(1));

            // A sorting frame is reported apart from the rest, and costs more: it orders ten thousand rows
            // over again, where another frame only lays out the sixty the area shows.
            Assert.That(NumberIn(counts, "sortingFrameMedianNanoseconds"), Is.Positive);
            Assert.That(NumberIn(counts, "otherFrameMedianNanoseconds"), Is.Positive);
            Assert.That(
                NumberIn(counts, "sortingFrameMedianNanoseconds"),
                Is.GreaterThan(NumberIn(counts, "otherFrameMedianNanoseconds")));

            // The frames time themselves inside the frames the bench times, so the pass's own maximum cannot
            // be smaller than the largest frame the load saw.
            Assert.That(
                NumberIn(scenario, "maximumNanoseconds"),
                Is.GreaterThanOrEqualTo(NumberIn(counts, "sortingFrameMaximumNanoseconds")));
        });
    }

    [Test]
    public void Bench_ATableLoadPass_ReportsWhatItsLastFrameLaidOutAndDrew()
    {
        var (exitCode, output, error) = Measured();
        var scenario = ScenarioIn(output);
        var lastFrame = scenario.GetProperty("lastTick");

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Ok), error);

            // The last frame of the pass, which is the last of the measured window and not a sorting frame.
            Assert.That(lastFrame.GetProperty("frame").GetInt64(), Is.EqualTo(WarmUpFrames + MeasuredFrames - 1));
            Assert.That(lastFrame.GetProperty("sorted").GetBoolean(), Is.False);
            Assert.That(NumberIn(lastFrame, "rowsLaidOut"), Is.EqualTo(TableLoadSize.Full.VisibleRows));
            Assert.That(NumberIn(lastFrame, "widgetsLaidOutAgain"), Is.EqualTo(1));

            // It drew the whole table it laid out: a row background and a box a cell, a run a cell and the
            // glyphs of their text.
            Assert.That(
                NumberIn(lastFrame, "quads"),
                Is.EqualTo(TableLoadSize.Full.VisibleRows * (1 + TableLoad.Columns)));
            Assert.That(
                NumberIn(lastFrame, "glyphRuns"),
                Is.EqualTo(TableLoadSize.Full.VisibleRows * TableLoad.Columns));
            Assert.That(
                NumberIn(lastFrame, "glyphs"),
                Is.GreaterThan(TableLoadSize.Full.VisibleRows * TableLoad.Columns));
        });
    }

    private static (int ExitCode, string Output, string Error) Measured()
    {
        using var folder = BaselinesFolder.Create();
        var path = folder.FilePath(FileName);
        BaselineFile.ReadFrom(path).Record(TestBench.Machine, Scenario, new ScenarioBaseline(0, 0, 0));
        using var output = new StringWriter();
        using var error = new StringWriter();
        using var suite = new EngineSuite();

        // The suite's own factory at a fast size: the wiring under test is the one the full-size pass runs.
        var exitCode = Program.Run(
            ["bench", Suite, "--json", "--baselines", path],
            output,
            error,
            TimeProvider.System,
            TestBench.Host,
            [suite.TableLoadScenarioOf(WarmUpFrames, MeasuredFrames, SortEveryFrames, Budget)]);

        return (exitCode, output.ToString(), error.ToString());
    }

    private static JsonElement ScenarioIn(string json) =>
        JsonDocument.Parse(json).RootElement.GetProperty("scenarios")[0];

    private static long NumberIn(JsonElement of, string name) => of.GetProperty(name).GetInt64();
}
