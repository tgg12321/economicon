// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The built sample mod held to the rules every simulation assembly is held to
/// (.claude/rules/determinism.md, work/m6-sample-mod/goal.md, *Done when*): one run of its scenario reaches
/// the same state hash at every tick however many threads its systems were given, the recording that run
/// left plays back to the same hash, a save made with the mod loaded carries the run on from where it was
/// made, and two peers of one game playing it in one process agree at every checkpoint. The mod's code is
/// not in this binary at all: it comes out of the pack its own build laid out, so what is proved here is a
/// modder's assembly in a run and not the engine's own.
/// </summary>
// Slow because the pack it reads is built from the packed feed, and because one of its runs deals the work
// of the tick out to thirty-two threads.
[Category("Slow")]
public class SampleCodeModDeterminismTests
{
    /// <summary>
    /// The thread counts one run of the scenario is played at, as the determinism rule names them: one, so
    /// nothing is dealt out at all, eight, the count the rule holds a system to, and thirty-two, more
    /// workers than the owner's PC has cores.
    /// </summary>
    private static readonly int[] TheThreadCounts = [1, 2, 8, 32];

    /// <summary>
    /// The ticks a whole run takes. Enough that a run broken into two parts has ticks on both sides of the
    /// save and the hash trail has something to differ in, and few enough that each of the runs below is a
    /// second of work.
    /// </summary>
    private const int Ticks = 12;

    /// <summary>The ticks the first part of the run that is saved and carried on takes.</summary>
    private const int TicksBeforeTheSave = 5;

    /// <summary>
    /// The ticks the part after it takes, so that the two parts together ran what the whole run above ran
    /// and their stores can be compared with its.
    /// </summary>
    private const int TicksAfterTheSave = Ticks - TicksBeforeTheSave;

    /// <summary>
    /// The peers the scenario is played as: two, which is the fewest a session has and all it takes for a
    /// peer's state to be able to differ from another's.
    /// </summary>
    private const int Peers = 2;

    // The runs of this fixture, each with a scenario, a run folder and, where it is read, a snapshot of its
    // own. The thread counts' runs are named after the count they were played at.
    private const string Peered = "peered";
    private const string Saving = "saving";
    private const string Carrying = "carrying-on";
    private const string Afresh = "afresh";

    /// <summary>
    /// The first row of the mod's store, written as a state query (docs/formats/state-query.md): the tally
    /// its system adds that part's step to every tick. Nothing here says what that step is - the runs are
    /// compared with each other, so the mod's own numbers stay in the mod's own def file.
    /// </summary>
    private const string TheFirstTally = "sample.code:tallies/0/0";

    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(3));

    // The econ built beside these tests, which is the program a player's game runs.
    private static readonly string Econ = Path.Combine(AppContext.BaseDirectory, "econ.dll");

    private readonly CommandResult[] _onEachThreadCount = new CommandResult[TheThreadCounts.Length];
    private readonly string[][] _trailOnEachThreadCount = new string[TheThreadCounts.Length][];

    private ScratchFolder _folder = null!;
    private BuildResult _build = null!;
    private string[] _packs = [];
    private CommandResult _peered = null!;
    private CommandResult _replay = null!;
    private CommandResult _saved = null!;
    private CommandResult _carriedOn = null!;
    private CommandResult _afresh = null!;
    private CommandResult _tallyOfTheWholeRun = null!;
    private CommandResult _tallyCarriedOn = null!;
    private CommandResult _tallyAfresh = null!;

    [OneTimeSetUp]
    public async Task RunTheBuiltModEveryWayAsync()
    {
        _folder = ScratchFolder.CreateOutsideTheRepository();
        _build = await SampleCodeModBuild.InAsync(_folder);
        if (_build.ExitCode != 0)
        {
            return;
        }

        _packs = [SampleCodeModScenario.TheBasePack, SampleCodeModBuild.PackIn(_folder)];

        for (var count = 0; count < TheThreadCounts.Length; count++)
        {
            _onEachThreadCount[count] = await RunAsync(
                NameOfTheRunOn(TheThreadCounts[count]),
                Ticks,
                "--threads",
                TheThreadCounts[count].ToString(CultureInfo.InvariantCulture));
            _trailOnEachThreadCount[count] = TheHashTrailOf(NameOfTheRunOn(TheThreadCounts[count]));
        }

        // The same scenario as two peers of one game in one process. It writes no run folder, so it is read
        // from what it printed rather than from a report, and two worker threads are what a peer gets here:
        // the threads a peer is given cannot reach a result, which the sweep above proves on its own.
        _peered = await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [
                Econ, "run", SampleCodeModScenario.WrittenIn(_folder, Peered, Ticks, _packs),
                "--peers", Peers.ToString(CultureInfo.InvariantCulture), "--threads", "2", "--json",
            ]);

        // The recording the single-threaded run left, played back from the file alone against the packs that
        // run was played with.
        _replay = await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [
                Econ, "replay", TheRunFile(NameOfTheRunOn(TheThreadCounts[0]), "replay.erpl"), "--json",
                .. _packs.SelectMany(pack => new[] { "--pack", pack }),
            ]);

        // The same ticks as the whole run above, in two parts: the first saves the world it ends with, the
        // second loads it and ticks the rest. The third runs the second part's ticks from nothing, as the
        // control for what loading the save brought.
        var save = _folder.PathOf("halfway.esav");
        _saved = await RunAsync(Saving, TicksBeforeTheSave, "--save", save);
        _carriedOn = await RunAsync(Carrying, TicksAfterTheSave, "--load", save);
        _afresh = await RunAsync(Afresh, TicksAfterTheSave);

        _tallyOfTheWholeRun = await InspectAsync(NameOfTheRunOn(TheThreadCounts[0]));
        _tallyCarriedOn = await InspectAsync(Carrying);
        _tallyAfresh = await InspectAsync(Afresh);
    }

    [OneTimeTearDown]
    public void RemoveTheFolder() => _folder.Dispose();

    /// <summary>
    /// The same hash at every tick of the run, on one thread and on thirty-two: the trail is the whole run
    /// tick by tick, so a mod whose state depended on how the work was dealt out would differ at the first
    /// tick it did, and the trail says which (goal.md, *Done when*). The bug this catches is a mod's system
    /// reaching a result through the scheduler rather than through its own ordered arithmetic - and, in this
    /// run, a base pack and an engine whose own systems do, since a mod shares the tick with them.
    /// </summary>
    [Test]
    public void RunOfTheModsScenario_OnOneTwoEightAndThirtyTwoThreads_HashesEveryTickTheSame()
    {
        Assert.That(_build.ExitCode, Is.Zero, _build.Output);
        Assert.Multiple(() =>
        {
            Assert.That(
                _onEachThreadCount.Select(run => run.ExitCode),
                Is.All.Zero,
                string.Join("\n", _onEachThreadCount.Select(run => run.Output)));

            // A trail of one tick, or of none, would compare equal while proving nothing: the run hashed
            // every tick it ran, so the trail is as long as the run.
            Assert.That(_trailOnEachThreadCount[0], Has.Length.EqualTo(Ticks));
            Assert.That(_trailOnEachThreadCount, Is.All.EqualTo(_trailOnEachThreadCount[0]));
        });
    }

    /// <summary>
    /// The recording the run left, played back from the file alone: every checkpoint of it was compared and
    /// none differed, and the hash the playback ended on is the hash the run ended on. The bug this catches
    /// is a mod whose state a replay cannot reproduce - state read from outside the world, or written in an
    /// order the recorded commands do not fix - which would part the playback from the run at the tick it
    /// first mattered (goal.md, *Done when*).
    /// </summary>
    [Test]
    public void ReplayOfTheRecordingThatRunLeft_ComparesEveryCheckpointAndEndsOnTheSameHash()
    {
        Assert.That(_build.ExitCode, Is.Zero, _build.Output);
        using var played = JsonDocument.Parse(_replay.StandardOutput);
        var replay = played.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(_replay.ExitCode, Is.Zero, _replay.Output);
            Assert.That(replay.GetProperty("pass").GetBoolean(), Is.True, _replay.Output);
            Assert.That(replay.GetProperty("firstDifferingTick").ValueKind, Is.EqualTo(JsonValueKind.Null));

            // Every checkpoint the recording holds, which is every tick the run ran: a playback that
            // compared none of them would pass as happily.
            Assert.That(replay.GetProperty("checkpoints").GetInt32(), Is.EqualTo(Ticks));
            Assert.That(replay.GetProperty("checkpointsCompared").GetInt32(), Is.EqualTo(Ticks));
            Assert.That(replay.GetProperty("finalHash").GetString(), Is.EqualTo(TheLastHashOfTheWholeRun()));
        });
    }

    /// <summary>
    /// The same scenario played as two peers of one game in one process, each peer with the mod's code
    /// loaded in a world of its own: every checkpoint of both peers' state was compared and they agreed, so
    /// the mod holds in a multiplayer session and not only in a run of its own (goal.md, *Done when*). The
    /// bug this catches is a mod whose state depends on anything a peer has to itself - which peer it is,
    /// which world object it was handed, static state shared between the two - which one run of one world
    /// cannot show at all.
    /// </summary>
    [Test]
    public void TheModsScenarioPlayedAsTwoPeers_ComparesEveryCheckpointAndThePeersAgree()
    {
        Assert.That(_build.ExitCode, Is.Zero, _build.Output);
        using var played = JsonDocument.Parse(_peered.StandardOutput);
        var peers = played.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(_peered.ExitCode, Is.Zero, _peered.Output);
            Assert.That(peers.GetProperty("pass").GetBoolean(), Is.True, _peered.Output);
            Assert.That(peers.GetProperty("peers").GetInt32(), Is.EqualTo(Peers));

            // Every tick of the run, because the scenario checkpoints every tick: a pair that compared no
            // checkpoint at all would agree as happily.
            Assert.That(peers.GetProperty("checkpointsCompared").GetInt64(), Is.EqualTo(Ticks));
            Assert.That(peers.GetProperty("checkpointsAgreed").GetBoolean(), Is.True, _peered.Output);
            Assert.That(peers.GetProperty("mismatches").GetArrayLength(), Is.Zero, _peered.Output);
        });
    }

    /// <summary>
    /// A save made with the mod loaded, loaded back into a run of the same packs, which then ticks the rest
    /// of the run: the mod's store ends where the whole run's store ended, so the state the save carried was
    /// the mod's own and the ticks after it went on from there (goal.md, *Done when*). The bug this catches
    /// is a mod's store that a save does not carry - saved as the zeros a world is built with, or rebuilt
    /// from its defs on load - which the run started afresh shows would read differently.
    /// </summary>
    [Test]
    public void RunLoadingASaveMadeWithTheModHalfwayThrough_CarriesTheModsStoreOnFromIt()
    {
        Assert.That(_build.ExitCode, Is.Zero, _build.Output);
        Assert.Multiple(() =>
        {
            Assert.That(_saved.ExitCode, Is.Zero, _saved.Output);
            Assert.That(_carriedOn.ExitCode, Is.Zero, _carriedOn.Output);
            Assert.That(_afresh.ExitCode, Is.Zero, _afresh.Output);

            // The run says it loaded a save made with these packs, so a run that quietly ignored the file
            // and ticked a fresh world is not what the numbers below are read from.
            Assert.That(
                _carriedOn.StandardOutput,
                Does.Contain("Save made with 2 packs: sample 1.0.0, sample.code 1.0.0"),
                _carriedOn.Output);

            Assert.That(ValueIn(_tallyCarriedOn), Is.EqualTo(ValueIn(_tallyOfTheWholeRun)));
            Assert.That(ValueIn(_tallyCarriedOn), Is.Not.EqualTo(ValueIn(_tallyAfresh)));

            // And not only the mod's own store: every tick after the save hashed the whole world as the one
            // run hashed it at that same tick, so what the save carried was the state the run stood in.
            Assert.That(
                TheHashTrailOf(Carrying),
                Is.EqualTo(_trailOnEachThreadCount[0].Skip(TicksBeforeTheSave)));
        });
    }

    /// <summary>The value <c>econ inspect</c> answered the query of the mod's first tally with.</summary>
    private static long ValueIn(CommandResult inspect)
    {
        using var answer = JsonDocument.Parse(inspect.StandardOutput);
        return answer.RootElement.GetProperty("value").GetInt64();
    }

    private static string NameOfTheRunOn(int threads) =>
        "threads-" + threads.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Every checkpoint of a run's report as "tick hash", in the order the run hashed them: two runs of one
    /// scenario are the same run only if these are the same, tick for tick.
    /// </summary>
    private string[] TheHashTrailOf(string run) =>
        [.. TheReportOf(run).GetProperty("hashTrail").EnumerateArray()
            .Select(entry => FormattableString.Invariant(
                $"{entry.GetProperty("tick").GetInt64()} {entry.GetProperty("hash").GetString()}"))];

    private string TheLastHashOfTheWholeRun() => _trailOnEachThreadCount[0][^1].Split(' ')[1];

    private JsonElement TheReportOf(string run) =>
        JsonDocument.Parse(File.ReadAllText(TheRunFile(run, "report.json"))).RootElement;

    private string RunsFolderFor(string run) => _folder.PathOf("runs-" + run);

    // A run makes a folder named after the run inside the one it was given, so the file is found rather than
    // spelled out: which run folder it is belongs to the run, not to this test.
    private string TheRunFile(string run, string name) =>
        Directory.EnumerateFiles(RunsFolderFor(run), name, SearchOption.AllDirectories).Single();

    private async Task<CommandResult> RunAsync(string run, int ticks, params string[] options) =>
        await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [
                Econ, "run", SampleCodeModScenario.WrittenIn(_folder, run, ticks, _packs),
                "--snapshot", "--runs", RunsFolderFor(run), .. options,
            ]);

    // The snapshot the run kept, answered on with that run's own packs named: the store belongs to the mod's
    // module, so inspect needs the pack's code to build a world that holds it.
    private async Task<CommandResult> InspectAsync(string run) =>
        await Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [
                Econ, "inspect", TheRunFile(run, "world.snapshot"), TheFirstTally, "--json",
                .. _packs.SelectMany(pack => new[] { "--pack", pack }),
            ]);
}
