// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The state the tools' speed scene is measured over: a store of a million rows, thirty-two metric series
/// and the two hundred systems beside them, all reachable through the state queries the inspector, the plots
/// and the profiler ask (work/m5-inspector-profiler/goal.md, <c>Performance</c>). A world that registered
/// fewer of any of them would let the scene report a load it never ran.
/// </summary>
[TestFixture]
public sealed class InspectedWorldTests
{
    private World _world = null!;
    private MetricSampler _metrics = null!;
    private JsonLinesLog _log = null!;
    private JobScheduler _jobs = null!;

    [OneTimeSetUp]
    public void BuildTheWorld()
    {
        _metrics = new MetricSampler(InspectedWorld.SampleCapacity);
        _log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        _jobs = new JobScheduler(threadCount: 1);
        _world = new WorldBuilder([new InspectedWorld(), new ScheduleLoadModule()])
        {
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Profiler = new Profiler(TimeProvider.System, capacity: 4),
            Jobs = _jobs,
            ChunkSize = 1,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 1,
        }.Build();
        _world.Advance();
    }

    [OneTimeTearDown]
    public void ReleaseTheWorld()
    {
        _jobs?.Dispose();
        _metrics?.Dispose();
        _log?.Dispose();
    }

    /// <summary>
    /// The store the inspector pages, asked for by its own ID exactly as a developer types it: a million rows
    /// in all, a page of sixteen of them, and the next page after this one.
    /// </summary>
    [Test]
    public void Store_AskedForByItsId_IsAMillionRowsPagedSixteenAtATime()
    {
        using var answer = JsonDocument.Parse(Asked(InspectedWorld.StoreId.ToString(), from: 0));

        Assert.Multiple(() =>
        {
            Assert.That(answer.RootElement.GetProperty("total").GetInt32(), Is.EqualTo(1_000_000));
            Assert.That(answer.RootElement.GetProperty("rows").GetArrayLength(), Is.EqualTo(16));
            Assert.That(answer.RootElement.GetProperty("next").GetInt32(), Is.EqualTo(16));
        });
    }

    /// <summary>
    /// Every series the plots draw is in the world's metric listing, under the name a plot of it is added by:
    /// a plot is refused when its name is no series the world holds.
    /// </summary>
    [Test]
    public void Metrics_OfTheWorld_HoldEveryOneOfTheThirtyTwoSeriesThePlotsDraw()
    {
        var listed = EverySeriesListed();

        Assert.Multiple(() =>
        {
            Assert.That(InspectedWorld.SeriesCount, Is.EqualTo(32));
            for (var series = 0; series < InspectedWorld.SeriesCount; series++)
            {
                Assert.That(listed, Does.Contain(InspectedWorld.SeriesName(series)));
            }
        });
    }

    /// <summary>
    /// What the profiler view reads: the two hundred systems the budget is written for, the world's own
    /// recorder, and the engine's command step that every world runs.
    /// </summary>
    [Test]
    public void Systems_AskedOfTheWorld_AreTheTwoHundredAndTheTwoNoWorldIsWithout()
    {
        using var answer = JsonDocument.Parse(Asked("systems", from: 0));

        Assert.That(
            answer.RootElement.GetProperty("total").GetInt32(),
            Is.EqualTo(ScheduleLoadModule.Systems + 2));
    }

    /// <summary>
    /// A tick writes the row it comes round to, so the store the inspector pages holds numbers a run put
    /// there rather than the zeros a store is built with.
    /// </summary>
    [Test]
    public void Run_OverATick_WritesTheTickIntoTheRowItComesRoundTo()
    {
        var before = _world.Tick;

        _world.Advance();

        Assert.That(((TableStore)_world.GetStore(InspectedWorld.StoreId)).Read<long>(0)[(int)before], Is.EqualTo(before));
    }

    private string Asked(string query, int from)
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery(query, out var parsed), Is.Null, query);
        using var answer = new MemoryStream();
        WorldStateJson.Write(
            _world,
            parsed,
            StatePage.Of(StateLimits.Of(16, 128), from, 16),
            answer,
            asText: null);
        return Encoding.UTF8.GetString(answer.ToArray());
    }

    private string EverySeriesListed()
    {
        var listed = new StringBuilder();
        for (var from = 0; from < InspectedWorld.SeriesCount + 16; from += 16)
        {
            listed.Append(Asked("metrics", from));
        }

        return listed.ToString();
    }
}
