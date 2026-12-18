// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// Every world of <c>econ run</c> and <c>econ sweep</c> is played the way a multiplayer game plays it: a
/// one-player session over a loopback transport at a turn delay of one tick, with every command of every
/// turn recorded in the run folder (principle 6, work/m2-play-sessions/goal.md). A run of a scenario that
/// scripts no command reaches exactly the state the same world reaches stepped directly, and every one of
/// its ticks was gated by its turn.
/// </summary>
public class RunSessionTests
{
    // Every tick a checkpoint, so what the two worlds are held to is the whole hash trail and not its last
    // entry alone.
    private const string DiagLoadHashedEveryTick = """
        {
          "formatVersion": 2,
          "name": "test:diag-load",
          "modules": [{ "id": "diag:load", "version": "1.0.0" }],
          "seed": 1,
          "ticks": 20,
          "settings": { "checkpointInterval": 1 }
        }
        """;

    // The stand-in mod's dispatch desk, which registers a command type of its own: what a log's header has
    // to name beside the engine's set-tunable, so a record naming its type by key alone reads back.
    private const string TheModsDispatchDesk = """
        {
          "formatVersion": 2,
          "name": "test:dispatch",
          "modules": [{ "id": "testmod:dispatch-desk", "version": "1.0.0" }],
          "seed": 1,
          "ticks": 4
        }
        """;

    private const int Ticks = 20;

    private const int TicksOfTheModsWorld = 4;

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
        _scenarios.Dispose();
        _runs.Dispose();
    }

    [Test]
    public void Run_OfAScenarioThatScriptsNoCommand_GivesTheHashTrailOfTheSameWorldSteppedDirectly()
    {
        var directly = TheTrailOfTheWorldSteppedDirectly();

        using var run = TheRunOf(DiagLoadHashedEveryTick, ModuleCatalog.OfTheEngine);
        AdvanceEveryTick(run, Ticks);

        Assert.Multiple(() =>
        {
            Assert.That(run.TrailFold, Is.EqualTo(directly.Fold));
            Assert.That(run.FinalHash, Is.EqualTo(directly.FinalHash));
        });
    }

    // What says the ticks were played and not stepped: a tick runs only once its turn has been gathered, so
    // a run of twenty ticks gathered the turn of every one of them.
    [Test]
    public void Run_OfEveryTickOfAScenario_GathersATurnForEachOfThem()
    {
        using var run = TheRunOf(DiagLoadHashedEveryTick, ModuleCatalog.OfTheEngine);
        AdvanceEveryTick(run, Ticks);

        Assert.Multiple(() =>
        {
            Assert.That(run.Session.LastGatheredTurnTick, Is.EqualTo(Ticks - 1));
            Assert.That(run.Session.SlotCount, Is.EqualTo(1));
            Assert.That(run.Session.TurnDelay, Is.EqualTo(1));
            Assert.That(run.Session.RecordsCommands, Is.True);
        });
    }

    [Test]
    public void Run_OfAnyScenario_LeavesTheCommandLogTheSessionGatheredInItsRunFolder()
    {
        string path;
        using (var run = TheRunOf(DiagLoadHashedEveryTick, ModuleCatalog.OfTheEngine))
        {
            AdvanceEveryTick(run, Ticks);
            run.Finish();
            path = run.Folder.PathOf(RunFiles.Commands);
        }

        var log = new CommandLogReader(File.ReadAllBytes(path));

        // A scenario that scripts no command gathered none, so the log holds its header alone.
        var recorded = log.TryReadNext(out _);
        var types = log.CommandTypes;

        Assert.Multiple(() =>
        {
            Assert.That(recorded, Is.False);
            Assert.That(types, Is.EqualTo(new[]
            {
                new NamespacedId(Tunables.CommandType), new NamespacedId(ContentReloads.CommandType),
            }));
        });
    }

    // The moddability rule: what is written out carries the string IDs the integers in it stand for, so a
    // mod's own command type reads back out of a run's log without the run's module list.
    [Test]
    public void Run_OfAModsWorld_NamesTheModsCommandTypeInTheCommandLogsHeader()
    {
        var catalog = new ModuleCatalog(() => new TestMod.DispatchModule());
        string path;
        using (var run = TheRunOf(TheModsDispatchDesk, catalog))
        {
            AdvanceEveryTick(run, TicksOfTheModsWorld);
            run.Finish();
            path = run.Folder.PathOf(RunFiles.Commands);
        }

        var log = new CommandLogReader(File.ReadAllBytes(path));

        Assert.That(log.CommandTypes, Does.Contain(TestMod.DispatchModule.Dispatch));
    }

    private static void AdvanceEveryTick(ScenarioRun run, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            Assert.That(run.AdvanceTick(), Is.True, "every tick of the run ran");
        }
    }

    // The same world the run plays, stepped with World.Advance and hashed on every tick, folded the way the
    // run folds its own trail (TrailFingerprint): what playing it may not change.
    private static (ulong Fold, ulong FinalHash) TheTrailOfTheWorldSteppedDirectly()
    {
        using var metrics = new MetricSampler(capacity: 1);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var world = DiagWorld.Of(
            [new DiagModule()],
            TimeProvider.System,
            new Profiler(TimeProvider.System, capacity: 1, threadCount: 1),
            metrics,
            log,
            checkpointInterval: 1);

        var fold = TrailFingerprint.OffsetBasis;
        var hash = 0UL;
        for (var tick = 0; tick < Ticks; tick++)
        {
            world.Advance();
            hash = world.FinalStateHash();
            fold = TrailFingerprint.Folded(TrailFingerprint.Folded(fold, (ulong)tick), hash);
        }

        return (fold, hash);
    }

    private ScenarioRun TheRunOf(string scenarioJson, ModuleCatalog catalog)
    {
        var scenario = ScenarioFile.ReadFrom(_scenarios.Write(scenarioJson));
        return ScenarioRun.Start(
            scenario,
            catalog,
            RunFolder.New(_runs.Path, TimeProvider.System),
            TimeProvider.System,

            // One thread: nothing of these worlds splits its work, and a thread count reaches no result.
            new JobScheduler(threadCount: 1),
            writesTrace: false,
            capturesHitches: false);
    }
}
