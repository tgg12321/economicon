// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.HotReload;
using Economicon.HotReload.Tests;
using Economicon.Net;
using Economicon.Render;
using Economicon.Session;
using Economicon.Sim;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Host.Tests;

/// <summary>
/// A game's values reloaded through a running host: the host ticks its world on the content a pack folder
/// held, a modder saves a def's value into that folder, and the reload the engine's own driver prepares in
/// the background is put in use by a command of a tick boundary, so the world runs on the new value from
/// that tick on and no system ever sees the database change under it (work/m5-mod-dev-mode/goal.md,
/// <i>Done when</i>, "Game values reload"). A reload the engine will not make leaves the world on the
/// content it had and says why, in the words the engine's own limits put it in.
/// </summary>
// A real folder, a real watcher and a real host: the save has to travel the way a modder's save does.
[Category("Slow")]
[NonParallelizable]
public class GameHostReloadsItsPacksTests
{
    /// <summary>The folder inside the test's own that the base pack is copied into.</summary>
    private const string Pack = "base";

    private const string ThingsFile = "defs/things.json";

    /// <summary>A def file nothing loaded, whose one thing is a def ID the running world never had.</summary>
    private const string AddedFile = "defs/extra.json";

    /// <summary>The def ID that file adds, which is what the engine's limits refuse the reload for.</summary>
    private const string AddedId = "sample:thing-003";

    /// <summary>What the pack writes as the first thing's count, and what the modder saves instead.</summary>
    private const long TheLoadedCount = 1;
    private const long TheSavedCount = 7;

    [Test]
    public void SomethingWasSaved_WhileAHostTicksOnTheWatchedPack_TicksOnTheNewValueFromATickBoundaryOn()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        using var run = HostOnAWatchedPack.Started(folder.PathOf(Pack));

        folder.SaveAtomically($"{Pack}/{ThingsFile}", TheThingsFileCounting(folder, TheSavedCount));
        run.WaitForAReload();
        var read = run.WhatTheWorldRead();

        Assert.Multiple(() =>
        {
            Assert.That(read[0], Is.EqualTo(TheLoadedCount), "the world started on the content the pack held");
            Assert.That(read, Does.Contain(TheSavedCount), "and reached the value that was saved");
            Assert.That(
                TheValuesFromTheChangeOn(read),
                Is.All.EqualTo(TheSavedCount),
                "a tick that read the new value was never followed by one that read the old");
            Assert.That(run.Logged("applied"), Does.Contain("Reload 1 applied"));
            Assert.That(run.WhyTheWorldKeptItsContent, Is.Null, "the world took the new content");
        });
    }

    [Test]
    public void SomethingWasSaved_WhenTheEnginesLimitsRefuseIt_KeepsTheContentAndSaysWhyInItsOwnWords()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom(Pack, BasePack.Folder);
        using var run = HostOnAWatchedPack.Started(folder.PathOf(Pack));

        folder.SaveAtomically($"{Pack}/{AddedFile}", TheThingFileOf(AddedId));
        run.WaitForAReload();
        var reason = run.WhyTheWorldKeptItsContent;
        var read = run.WhatTheWorldRead();

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.All.EqualTo(TheLoadedCount), "the world went on with the content it had");
            Assert.That(reason, Does.Contain(AddedId), "the reason names what the engine refused it for");
            Assert.That(reason, Does.Contain("still running on the content it had"));
            Assert.That(run.Logged("refused"), Does.Contain(AddedId));
        });
    }

    /// <summary>
    /// The pack's own things file with the first thing's count saved as <paramref name="count"/>: a modder's
    /// edit to one value of one def, with every other line of the file exactly as the pack shipped it.
    /// </summary>
    private static string TheThingsFileCounting(WatchFolder folder, long count) =>
        File.ReadAllText(folder.PathOf($"{Pack}/{ThingsFile}"))
            .Replace(
                FormattableString.Invariant($"\"count\": {TheLoadedCount},"),
                FormattableString.Invariant($"\"count\": {count},"),
                StringComparison.Ordinal);

    /// <summary>A def file of one whole thing, whose ID the running world never loaded.</summary>
    private static string TheThingFileOf(string id) => FormattableString.Invariant(
        $$"""
          [{
            "type": "sample:thing",
            "id": "{{id}}",
            "count": 3,
            "rate": 0.5,
            "enabled": true,
            "label": "a thing the world never loaded",
            "needs": "sample:thing-001",
            "steps": [],
            "measure": { "weight": 0.5, "limit": 2 }
          }]
          """);

    // Every value the world read from the tick it first read the saved one, which is what "from that tick on"
    // means: a database swapped in at a tick boundary is the one every later tick reads.
    private static IEnumerable<long> TheValuesFromTheChangeOn(long[] read) =>
        read.SkipWhile(value => value == TheLoadedCount);

    /// <summary>
    /// A host ticking a world on the content of one pack folder, with the engine's reload driver on its tick
    /// boundary exactly as a game's own program puts it there: the driver is asked what an edit came to once
    /// the tick that closed is behind it, and the payload it hands back is submitted as that tick's own order.
    /// </summary>
    private sealed class HostOnAWatchedPack : IDisposable
    {
        // What the world reads of the first thing's count on every tick it runs, written by the simulation
        // thread and read once the host has been disposed and that thread joined.
        private readonly List<long> _read = [];
        private readonly MemoryStream _lines = new();
        private readonly MetricSampler _metrics = new(8);
        private readonly LoopbackNetwork _network = new(
            1, PlaySessionBuilder.DefaultMessageByteLimit, LoopbackNetwork.DefaultInboxByteCapacity);

        private readonly JsonLinesLog _log;
        private readonly GameHost _host;
        private PackReloads? _reloads;

        private HostOnAWatchedPack(string packFolder)
        {
            _log = new JsonLinesLog(_lines, world: 1, LogLevel.Information);
            _host = new GameHost(
                _log, new RendererSettings(2, 1, RendererSettings.DefaultUploadBytesPerFrame), 8, 8);
            try
            {
                _host.StartSimulation(1, 4, ContentReload.ByteCount, jobs => Bind(packFolder, jobs));
            }
            catch
            {
                this.Dispose();
                throw;
            }
        }

        /// <summary>Why the world is still running on the content it had, as the driver answers a frame.</summary>
        public string? WhyTheWorldKeptItsContent => Reloads.WhyTheWorldKeptItsContent;

        private PackReloads Reloads =>
            _reloads ?? throw new InvalidOperationException("The simulation has not been bound yet.");

        public static HostOnAWatchedPack Started(string packFolder) => new(packFolder);

        /// <summary>Waits for the driver to record one reload, whatever became of it.</summary>
        public void WaitForAReload() => Assert.That(
            SpinWait.SpinUntil(() => Reloads.Recorded > 0, TimeSpan.FromSeconds(30)),
            Is.True,
            "no reload was recorded while the host ticked");

        /// <summary>
        /// What the world read on each of its ticks, once the host is stopped and its simulation thread
        /// joined: a list the simulation thread filled is read after it has finished with it.
        /// </summary>
        public long[] WhatTheWorldRead()
        {
            _host.RequestStop();
            _host.Dispose();
            return [.. _read];
        }

        /// <summary>The one logged line holding <paramref name="word"/>, as a reader of the run sees it.</summary>
        public string Logged(string word)
        {
            _log.Dispose();
            return new StreamReader(new MemoryStream(_lines.ToArray())).ReadToEnd()
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Single(line => line.Contains(word, StringComparison.Ordinal));
        }

        public void Dispose()
        {
            _host?.Dispose();
            _reloads?.Dispose();
            _log?.Dispose();
            _metrics.Dispose();
            _lines.Dispose();
        }

        // The one wiring a game's program writes: the world on the pack's content, the session over it, the
        // driver over the same folder the content came from, and the driver asked at every tick boundary.
        private SessionPort Bind(string packFolder, JobScheduler jobs)
        {
            var loaded = LoadedContent.Of(packFolder);
            IModule[] modules = [new SampleModule(), new EngineDefsModule(), new WatchingModule(_read)];
            var world = new WorldBuilder(modules)
            {
                Seed = new WorldSeed(1),
                Time = TimeProvider.System,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(TimeProvider.System, 8),
                Jobs = jobs,
                // Whatever the pack's own world settings say, which is where a world built from content
                // takes its chunk size from (WorldBuilder.ChunkSize).
                ChunkSize = 64,
                Defs = loaded.Defs,
                Rules = loaded.Rules,
                MaximumLiveEntityIds = 1,
                TimedTickCapacity = 1,
            }.Build();
            var session = new PlaySessionBuilder(world, _network.PeerAt(0))
            {
                SlotCount = 1,
                TurnDelay = 1,
                CommandTypes = [new NamespacedId(ContentReloads.CommandType)],
            }.Build();
            _reloads = PackReloads.Over(world, _log, [packFolder], modules, limit: 8)
                ?? throw new InvalidOperationException("The driver watched no folder.");
            return new SessionPort(
                session.TryAdvance,
                session.Submit,
                () => session.Tick,
                world.StateHashNow,
                _ => TheReloadOf(session));
        }

        // What an edit to the watched folder came to, once the tick that closed is behind it: the command
        // that puts a staged candidate in use is this tick's own order, so the swap lands at the start of the
        // next tick and never inside one.
        private void TheReloadOf(PlaySession session)
        {
            if (Reloads.TickClosed(out var reload))
            {
                _ = session.Submit(0, new NamespacedId(ContentReloads.CommandType), reload);
            }
        }
    }
}
