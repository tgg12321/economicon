// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a query of a snapshot on disk costs at the size the epic measures it at: the <c>autosave-load</c>
/// scenario's own world, whose large grid is a million rows by four 8-byte columns, written to a file as the
/// scenario's saves are written and queried for the default page of that grid. The budget is 100 ms from the
/// file to the finished JSON, reading, checking and decompressing whatever the page needs all counting
/// (goal.md, <c>How it is measured</c>, Snapshot query). The world the saved state is read into is built
/// once, as a host that answers a query builds one.
/// </summary>
public class SnapshotQueryCostTests
{
    // The budget this task's answer is held to (goal.md, Performance).
    private const double BudgetMilliseconds = 100;

    // The save numbers the engine's own autosave-load bench pass uses (EngineSuite.AutosaveLoad.cs), so the
    // file this measures is written and read back the way that scenario's saves are.
    private const int ChunkBytes = 256 * 1024;
    private const int MaxUncompressedBytes = 150_000_000;

    // The read limit of the host doing the measuring: the default page is the scenario's own page size, and
    // nothing here asks for more rows than that.
    private const int LargestPage = 1_000;

    private const int WarmUpQueries = 1;
    private const int MeasuredQueries = 9;

    private string _folder = null!;

    /// <summary>The shipped scenario file, as it is published beside the binary.</summary>
    private static string ScenarioPath =>
        Path.Combine(AppContext.BaseDirectory, "scenarios", "autosave-load.json");

    [SetUp]
    public void MakeTheSnapshotFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), $"economicon-snapshot-query-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public void RemoveTheSnapshotFolder()
    {
        foreach (var file in Directory.GetFiles(_folder))
        {
            File.Delete(file);
        }

        Directory.Delete(_folder);
    }

    // The scenario's world is 32 MB of grid beside a hundred thousand entities: building it, filling it and
    // writing its snapshot is seconds of work, not a fast test's millisecond.
    [Test]
    [Category("Slow")]
    public void Write_TheLargeStoresDefaultPageFromTheScenariosSnapshotOnDisk_IsInsideTheQueryBudget()
    {
        var scenario = ScenarioFile.ReadFrom(ScenarioPath);
        var page = StateLimits.Of(scenario.Settings.PageSize, LargestPage).FirstPage;
        var query = QueryOf(AutosaveLoadModule.GridId.ToString());
        var file = Path.Combine(_folder, "autosave-load.snapshot");
        using var runs = RunsFolder.Create();
        using var jobs = new JobScheduler(scenario.Settings.WorkerThreads ?? JobThreads.Default);
        WriteTheSnapshotOf(scenario, runs, jobs, file);

        var builtTheWorldAt = Stopwatch.GetTimestamp();
        using var reading = StartARunOf(scenario, runs, jobs);
        var worldMilliseconds = Stopwatch.GetElapsedTime(builtTheWorldAt).TotalMilliseconds;

        var milliseconds = new double[MeasuredQueries];
        var json = string.Empty;
        var fileBytes = new FileInfo(file).Length;
        var bytesRead = 0L;
        for (var at = 0; at < WarmUpQueries + MeasuredQueries; at++)
        {
            var startedAt = Stopwatch.GetTimestamp();
            using var answer = new MemoryStream();
            using (var from = File.OpenRead(file))
            {
                bytesRead = SavedWorldStateJson.WriteFrom(
                    from, ChunkBytes, MaxUncompressedBytes, reading.World, query, page, answer);
            }

            var took = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
            if (at >= WarmUpQueries)
            {
                milliseconds[at - WarmUpQueries] = took;
            }

            json = Encoding.UTF8.GetString(answer.ToArray());
        }

        // The budget holds the middle query, not the slowest: on a busy PC one query in nine can wait on the
        // scheduler for longer than the whole budget (211 ms once on CI's macOS runner, 3.7 ms idle), which
        // says nothing about what a query costs. The slowest is still printed for the record.
        var middle = milliseconds.Order().ElementAt(MeasuredQueries / 2);
        var slowest = milliseconds.Max();
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"Snapshot file {fileBytes} bytes, of which the query read {bytesRead}. World built in {worldMilliseconds:F1} ms."));
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"Whole query: {Listed(milliseconds)} ms; middle {middle:F1} ms, slowest {slowest:F1} ms."));
        TestContext.Out.WriteLine(FormattableString.Invariant(
            $"Collections while querying: {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}."));
        TestContext.Out.WriteLine(json);

        var answered = JsonDocument.Parse(json).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(middle, Is.LessThan(BudgetMilliseconds));
            Assert.That(
                answered.GetProperty("total").GetInt32(),
                Is.EqualTo(AutosaveLoadModule.ScenarioGridWidth * AutosaveLoadModule.ScenarioGridHeight));
            Assert.That(answered.GetProperty("rows").GetArrayLength(), Is.EqualTo(scenario.Settings.PageSize));
            Assert.That(answered.GetProperty("next").GetInt32(), Is.EqualTo(scenario.Settings.PageSize));

            // The page's own chunks and the snapshot's chunk headers, not the file: a page read decompresses
            // the opening and the one or two chunks the rows sit in (progress.md, T9).
            Assert.That(bytesRead, Is.LessThan(fileBytes / 10));
        });
    }

    // The scenario's world, filled as a run of it fills it, written at the chunk size its saves use.
    private static void WriteTheSnapshotOf(ScenarioFile scenario, RunsFolder runs, JobScheduler jobs, string file)
    {
        using var run = StartARunOf(scenario, runs, jobs);
        for (var tick = 0; tick < new CoreLoadModule().FillTicks; tick++)
        {
            run.AdvanceTick();
        }

        using var to = File.Create(file);
        WorldSnapshot.Of(run.World).WriteTo(to, ChunkBytes);
    }

    // The scenario's own world, built the way econ run builds it: the saved state and the world it is read
    // into both come from here, so neither is a shape this test invented.
    private static ScenarioRun StartARunOf(ScenarioFile scenario, RunsFolder runs, JobScheduler jobs) =>
        ScenarioRun.Start(
            scenario, ModuleCatalog.OfTheEngine, RunFolder.New(runs.Path, TimeProvider.System),
            TimeProvider.System, jobs, writesTrace: false, capturesHitches: false);

    private static string Listed(double[] milliseconds) =>
        string.Join(", ", milliseconds.Select(each => each.ToString("F1", CultureInfo.InvariantCulture)));

    private static StateQuery QueryOf(string text)
    {
        var whyNot = StateQuery.ReasonItIsNotAQuery(text, out var query);
        Assert.That(whyNot, Is.Null);
        return query;
    }
}
