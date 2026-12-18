// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Sim;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The verb <c>econ replay &lt;replay&gt;</c>: a recorded run played back from its replay alone and held to
/// the hash of every checkpoint the recording took (design section 6). What the verb says is what a tool
/// acts on: exit 0 with every checkpoint equal, the first tick whose hash differs, or the tick and system a
/// playback threw in.
/// </summary>
public class ReplayCommandTests
{
    private const int Ok = 0;
    private const int Differed = 1;
    private const int UsageError = 2;
    private const int EngineError = 3;

    private const string OneThread = "1";
    private const string EightThreads = "8";

    private const string ReplayFile = "replay.erpl";

    // Which bytes of a replay say which engine version recorded it: the four right after the magic and the
    // layout version (docs/formats/replay-file.md). The writer only ever writes this build's own, so a
    // replay of another engine version is made by writing over them.
    private const int SimulationVersionAt = 5;
    private const int AnotherEngineVersion = EngineInfo.SimulationVersion + 1;

    // The tick the throwing module breaks on while the replay plays back, and the one that never breaks,
    // which is what records the replay: a whole recording played back by a module that has started throwing.
    private const int FailsAt = 3;
    private const int NeverFails = -1;

    // A module that throws in the very first tick: the run ends before it hashed a tick, so the replay it
    // leaves holds no checkpoint at all, which is a recording a playback can prove nothing about.
    private const int FailsOnTheFirstTick = 0;

    // Where a recording of the turn-order scenario ends its command log, before the first checkpoint it
    // wrote: a file cut off there is a whole replay to the reader and holds nothing to compare (adversary
    // round 1, finding 1).
    private const int TheLogOnlyHeadBytes = 197;

    // How many numbers a replay's head records a world's inputs as, and one of them no world can be built at.
    private const int WorldInputCount = 10;

    private const int RoomForNoEntities = -1;

    // The turn-order scenario's first order is a mark of 1 applied in its tick 1, so a replay whose first
    // order carries another mark writes another trail from that tick on, and the hash of that checkpoint is
    // the first that differs.
    private const byte AnotherMark = 2;
    private const int TheFirstMarkedTick = 1;

    // The tick a recording made over a snapshot starts from and the tick it runs to: the world has run six
    // ticks by its end and the recording holds the last three of them.
    private const int TheSnapshotTick = 3;

    private const int TheTickRecordedTo = 6;

    // Every tick of the recorded world hashed, so every tick it records is a checkpoint a playback compares.
    private const int EveryTick = 1;

    // The reload a recording holds, as a host's own reload records one: the tick the swap applied at, the
    // fingerprint of the content it put in use, the staging it was for, and the slot and sequence a host
    // submits under. Tick 3 leaves ticks before it for the playback to compare and orders after it in the
    // log, so the refusal is not the end of the recording either way.
    private const long TheReloadTick = 3;
    private const ulong TheReloadedContent = 0x0123_4567_89AB_CDEF;
    private const long TheFirstStaging = 1;
    private const int TheReloadingSlot = 0;
    private const long TheReloadSequence = long.MaxValue;

    /// <summary>The diag module registers no command, so a recording of it records no command type.</summary>
    private static readonly NamespacedId[] NoCommandTypes = [];

    private static readonly DateTimeOffset Now = new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);

    private RunsFolder _runs = null!;
    private ScenarioFolder _files = null!;

    [SetUp]
    public void MakeTheFolders()
    {
        _runs = RunsFolder.Create();
        _files = ScenarioFolder.Create();
    }

    [TearDown]
    public void RemoveTheFolders()
    {
        _runs.Dispose();
        _files.Dispose();
    }

    /// <summary>
    /// Every scenario the engine ships plays back from its replay alone: the world rebuilt from what the
    /// replay records, the orders it logged applied again, every checkpoint the run took equal, and the
    /// playback ending on the hash the run ended on.
    /// </summary>
    [TestCase("diag-load.json")]
    [TestCase("turn-order.json")]
    [TestCase("autosave-load.json", Category = "Slow")]
    [TestCase("core-load.json", Category = "Slow")]
    public void Replay_OfTheReplayOfAScenarioTheEngineShips_MatchesEveryCheckpointAndEndsOnTheRunsFinalHash(
        string file)
    {
        var folder = TheRunOf(Shipped(file));
        var trail = TheHashTrailIn(folder);

        var exitCode = ReplayOf(folder, out var output, out var error, "--json");

        var summary = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(summary.GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(summary.GetProperty("checkpoints").GetInt32(), Is.EqualTo(trail.Length));
            Assert.That(summary.GetProperty("checkpointsCompared").GetInt32(), Is.EqualTo(trail.Length));
            Assert.That(summary.GetProperty("finalHash").GetString(), Is.EqualTo(trail[^1]));
            Assert.That(summary.GetProperty("firstDifferingTick").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    /// <summary>
    /// A replay plays back the same however many threads it is played on, whichever count recorded it: the
    /// thread count is the host's and not the world's, so it is not in the replay at all
    /// (.claude/rules/determinism.md, thread counts 1 and 8).
    /// </summary>
    [TestCase(OneThread, EightThreads)]
    [TestCase(EightThreads, OneThread)]
    public void Replay_OnAnotherThreadCountThanTheRecordings_MatchesEveryCheckpoint(
        string recording, string playback)
    {
        var folder = TheRunOn(Shipped("turn-order.json"), recording);
        var trail = TheHashTrailIn(folder);

        var exitCode = ReplayOn(folder, playback, out var output, out var error, "--json");

        var summary = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(summary.GetProperty("checkpointsCompared").GetInt32(), Is.EqualTo(trail.Length));
            Assert.That(summary.GetProperty("finalHash").GetString(), Is.EqualTo(trail[^1]));
        });
    }

    /// <summary>
    /// A replay with one order changed is another run: the verb says which checkpoint tick first differs and
    /// both of its hashes, and exits 1, so a tool comparing two runs has the tick to look at.
    /// </summary>
    [Test]
    public void Replay_OfAReplayWithOneOrderChanged_NamesTheFirstTickThatDiffersWithBothHashes()
    {
        var folder = TheRunOf(Shipped("turn-order.json"));
        var recorded = TheHashTrailIn(folder)[TheFirstMarkedTick];
        var path = _files.WriteBytes("changed.erpl", WithAnotherFirstMark(TheReplayIn(folder)));

        var exitCode = ReplayThe(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Differed, string.Empty)));
            Assert.That(output, Does.Contain($"tick {TheFirstMarkedTick}"));
            Assert.That(output, Does.Contain(recorded));
            Assert.That(TheHashesIn(output), Has.Length.EqualTo(2));
        });
    }

    // The same difference as JSON: which tick, and both hashes beside it, for the tool that reads it.
    [Test]
    public void Replay_OfAReplayWithOneOrderChanged_WithJson_GivesTheTickAndBothHashes()
    {
        var folder = TheRunOf(Shipped("turn-order.json"));
        var recorded = TheHashTrailIn(folder)[TheFirstMarkedTick];
        var path = _files.WriteBytes("changed.erpl", WithAnotherFirstMark(TheReplayIn(folder)));

        var exitCode = ReplayThe(path, out var output, out _, "--json");

        var summary = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(Differed));
            Assert.That(summary.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(summary.GetProperty("firstDifferingTick").GetInt64(), Is.EqualTo(TheFirstMarkedTick));
            Assert.That(summary.GetProperty("recordedHash").GetString(), Is.EqualTo(recorded));
            Assert.That(summary.GetProperty("playedHash").GetString(), Is.Not.EqualTo(recorded));
        });
    }

    /// <summary>
    /// A system that throws while the replay plays back is an engine error, not a difference: the verb names
    /// the tick, the system and the module, and exits 3.
    /// </summary>
    [Test]
    public void Replay_OfAReplayWhoseSystemThrowsWhilePlayedBack_NamesTheTickAndTheSystem()
    {
        var folder = TheRunOf(_files.Write(ThrowingScenario), new ModuleCatalog(() => new ThrowingModule(NeverFails)));

        var exitCode = ReplayOf(
            folder, new ModuleCatalog(() => new ThrowingModule(FailsAt)), out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain($"tick {FailsAt}"));
            Assert.That(error, Does.Contain(ThrowingModule.SystemId));
            Assert.That(error, Does.Contain(ThrowingModule.Named));
            Assert.That(error, Does.Contain(ThrowingModule.Said));
            Assert.That(output, Is.Empty);
        });
    }

    /// <summary>
    /// A recording that holds no checkpoint is never a pass: there is nothing in it to hold a playback to,
    /// so a playback of it proves nothing, however cleanly it ran. A run whose first tick throws leaves
    /// exactly that recording, because a failed run still leaves its replay.
    /// </summary>
    [Test]
    public void Replay_OfARecordingThatHoldsNoCheckpoint_SaysThereIsNothingToCompareAndDoesNotPass()
    {
        var catalog = new ModuleCatalog(() => new ThrowingModule(FailsOnTheFirstTick));
        var folder = TheFailedRunOf(_files.Write(ThrowingScenario), catalog);
        Assert.That(
            TheReplayIn(folder).Checkpoints, Is.Empty, "a run that throws in tick 0 hashed no tick at all");

        var exitCode = ReplayOf(folder, catalog, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((UsageError, string.Empty)));
            Assert.That(output, Does.Contain("no checkpoint"));
            Assert.That(output, Does.Contain("Fail"));
        });
    }

    // The same recording as JSON: a tool reads that the playback did not pass and that there was nothing in
    // the recording to compare it with.
    [Test]
    public void Replay_WithJsonOfARecordingThatHoldsNoCheckpoint_SaysItDidNotPass()
    {
        var catalog = new ModuleCatalog(() => new ThrowingModule(FailsOnTheFirstTick));
        var folder = TheFailedRunOf(_files.Write(ThrowingScenario), catalog);

        var exitCode = ReplayOf(folder, catalog, out var output, out _, "--json");

        var summary = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(summary.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(summary.GetProperty("checkpoints").GetInt32(), Is.Zero);
            Assert.That(summary.GetProperty("checkpointsCompared").GetInt32(), Is.Zero);
        });
    }

    /// <summary>
    /// A recording cut off at the end of its command log reads back as a whole replay holding no checkpoint,
    /// which is the shape a truncated file takes: it is refused too, not called a pass.
    /// </summary>
    [Test]
    public void Replay_OfARecordingCutOffAtItsCommandLog_SaysThereIsNothingToCompareAndDoesNotPass()
    {
        var whole = File.ReadAllBytes(Path.Combine(TheRunOf(Shipped("turn-order.json")), ReplayFile));
        var path = _files.WriteBytes("log-only.erpl", whole[..TheLogOnlyHeadBytes]);
        Assert.That(
            TheReplayAt(path).Checkpoints, Is.Empty, "the cut keeps the recording's log and no checkpoint");

        var exitCode = ReplayThe(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((UsageError, string.Empty)));
            Assert.That(output, Does.Contain("no checkpoint"));
        });
    }

    /// <summary>
    /// A checkpoint of a tick no world of the recording's inputs hashes again is one a playback would walk
    /// past in silence, so every checkpoint the recording holds has to have been compared for a playback to
    /// pass: the recording's last checkpoint written twice is compared once, and that is a failure.
    /// </summary>
    [Test]
    public void Replay_OfARecordingWithACheckpointAtNoTickTheWorldHashes_CountsItAndDoesNotPass()
    {
        var replay = TheReplayIn(TheRunOf(Shipped("turn-order.json")));
        var path = _files.WriteBytes("checkpoint-twice.erpl", WithItsLastCheckpointTwice(replay));

        var exitCode = ReplayThe(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Differed, string.Empty)));
            Assert.That(
                output, Does.Contain("1 of the recording's checkpoints are at no tick this world hashes"));
        });
    }

    // A command line the verb cannot take says what it takes: no replay at all, or an option it has not.
    [TestCase("")]
    [TestCase("--nonsense")]
    public void Replay_WithACommandLineItCannotTake_SaysWhatItTakes(string option)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = Program.Run(
            option.Length == 0 ? ["replay"] : ["replay", option],
            output,
            error,
            new FakeClock(Now),
            ModuleCatalog.OfTheEngine);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error.ToString(), Does.Contain(Verbs.Replay.Usage));
            Assert.That(output.ToString(), Is.Empty);
        });
    }

    // A replay this host cannot read is a usage error naming the path: a file that is not there, a folder,
    // and bytes that are no replay at all.
    [Test]
    public void Replay_OfAFileThatIsNotThere_SaysSoWithThePath()
    {
        var path = _files.PathOf("no-such-run.erpl");

        var exitCode = ReplayThe(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain(path));
            Assert.That(output, Is.Empty);
        });
    }

    [Test]
    public void Replay_OfAFolder_SaysSoWithThePath()
    {
        var exitCode = ReplayThe(_files.Path, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain(_files.Path));
        });
    }

    [Test]
    public void Replay_OfBytesThatAreNoReplay_SaysSoWithThePath()
    {
        var path = _files.WriteBytes("not-a-replay.erpl", Encoding.UTF8.GetBytes("this is not a replay"));

        var exitCode = ReplayThe(path, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain(path));
        });
    }

    /// <summary>
    /// A recording cut off at the end of its head is a whole replay to the reader, holding no command log at
    /// all, and only the log's own reader can refuse it: the verb refuses it the way it refuses a file it
    /// cannot read, naming the path and what was wrong, rather than letting the playback throw where nobody
    /// catches it (adversary round 1, finding 2).
    /// </summary>
    [Test]
    public void Replay_OfARecordingCutOffBeforeItsCommandLog_SaysItCannotBePlayedBackWithThePath()
    {
        var whole = File.ReadAllBytes(Path.Combine(TheRunOf(Shipped("turn-order.json")), ReplayFile));
        var path = _files.WriteBytes("head-only.erpl", whole[..TheHeadBytesOf(whole)]);

        var exitCode = ReplayThe(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain(path).And.Contain("the opening bytes"));
            Assert.That(output, Is.Empty);
        });
    }

    // A flipped byte in the command log is damage the replay reader cannot see, because it does not read
    // inside a chunk: the playback's refusal is the verb's, naming the path and what was wrong.
    [Test]
    public void Replay_OfARecordingWhoseCommandLogIsDamaged_SaysItCannotBePlayedBackWithThePath()
    {
        var whole = File.ReadAllBytes(Path.Combine(TheRunOf(Shipped("turn-order.json")), ReplayFile));
        var path = _files.WriteBytes("damaged-log.erpl", WithADamagedCommandLog(whole));

        var exitCode = ReplayThe(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain(path).And.Contain("command log"));
            Assert.That(output, Is.Empty);
        });
    }

    // Room for no entities at all is a world the playback cannot build, and the reader refuses the number
    // before a playback is tried, naming the input and the value.
    [Test]
    public void Replay_OfARecordingWithRoomForNoEntities_SaysItCannotBeReadWithThePath()
    {
        var whole = File.ReadAllBytes(Path.Combine(TheRunOf(Shipped("turn-order.json")), ReplayFile));
        var path = _files.WriteBytes("no-entities.erpl", WithRoomForNoEntities(whole));

        var exitCode = ReplayThe(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain(path).And.Contain("maximum live entity IDs"));
            Assert.That(output, Is.Empty);
        });
    }

    /// <summary>
    /// A replay recorded by a module this binary has not cannot be played back: the verb says which module
    /// the replay names, at which version, and that the playback has no module of that name, and exits 2.
    /// </summary>
    [Test]
    public void Replay_OfAReplayRecordedByAModuleThisBinaryHasNot_SaysWhichModuleAndThatItHasNone()
    {
        var folder = TheRunOf(_files.Write(ThrowingScenario), new ModuleCatalog(() => new ThrowingModule(NeverFails)));

        var exitCode = ReplayOf(folder, out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain($"module '{ThrowingModule.Named}' version 1.0.0"));
            Assert.That(error, Does.Contain($"no module '{ThrowingModule.Named}'"));
        });
    }

    /// <summary>
    /// A replay recorded by another engine version is refused before a tick of it runs: the verb names the
    /// path, says which version recorded the replay and which one this build is, and exits 2 (design
    /// section 6).
    /// </summary>
    [Test]
    public void Replay_OfAReplayRecordedByAnotherEngineVersion_SaysBothVersionsAndExitsTwo()
    {
        var path = TheReplayOfAnotherEngineVersion(TheRunOf(Shipped("turn-order.json")));

        var exitCode = ReplayThe(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain(path));
            Assert.That(error, Does.Contain(FormattableString.Invariant(
                $"it records {AnotherEngineVersion}, and the playback has {EngineInfo.SimulationVersion}")));
            Assert.That(output, Is.Empty);
        });
    }

    /// <summary>
    /// What <c>econ replay --json</c> says of a replay it refuses, field for field: that the playback did
    /// not pass, what differs, what the replay records of it, what the playback has instead and the line a
    /// person reads. A tool reads <c>pass</c> of a refusal as it does of a playback.
    /// </summary>
    [Test]
    public void Replay_WithJsonOfAReplayRecordedByAnotherEngineVersion_SaysWhatDiffersFieldForField()
    {
        var path = TheReplayOfAnotherEngineVersion(TheRunOf(Shipped("turn-order.json")));

        var exitCode = ReplayThe(path, out var output, out var error, "--json");

        Assert.That(exitCode, Is.EqualTo(UsageError));
        Assert.That(error, Does.Contain(path));
        Golden.Verify(output, "ReplayRefusedJson");
    }

    // The run's replay with another engine version written over the one that recorded it, as a file of its
    // own: the run folder keeps the replay the run wrote.
    private string TheReplayOfAnotherEngineVersion(string folder)
    {
        var bytes = File.ReadAllBytes(Path.Combine(folder, ReplayFile));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(SimulationVersionAt), AnotherEngineVersion);
        return _files.WriteBytes("recorded-elsewhere.erpl", bytes);
    }

    /// <summary>
    /// A recording whose run reloaded its content is played up to the tick the swap applied at and then
    /// refused: the verb names the path, the tick, the content the recording was made over and the content
    /// the reload put in use, and exits 3 (work/m3-hot-reload/goal.md, Replay and save boundary).
    /// </summary>
    [Test]
    public void Replay_OfARecordingThatReloadedItsContent_SaysTheTickAndBothFingerprintsAndExitsThree()
    {
        var path = TheReplayWithAReload(TheRunOf(Shipped("turn-order.json")));

        var exitCode = ReplayThe(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(EngineError));
            Assert.That(error, Does.Contain(path));
            Assert.That(error, Does.Contain($"reloaded its content at tick {TheReloadTick}"));
            Assert.That(error, Does.Contain(TheReplayAt(path).Content.WithItsParts()));
            Assert.That(error, Does.Contain(FormattableString.Invariant($"0x{TheReloadedContent:X16}")));
            Assert.That(output, Is.Empty);
        });
    }

    /// <summary>
    /// What <c>econ replay --json</c> says of a recording it stopped at a reload, field for field: that the
    /// playback did not pass, the tick the reload applied at, the content on both sides of it and the line a
    /// person reads. A tool reads the tick and the two fingerprints without reading English.
    /// </summary>
    [Test]
    public void Replay_WithJsonOfARecordingThatReloadedItsContent_SaysTheReloadFieldForField()
    {
        var path = TheReplayWithAReload(TheRunOf(Shipped("turn-order.json")));

        var exitCode = ReplayThe(path, out var output, out var error, "--json");

        Assert.That(exitCode, Is.EqualTo(EngineError));
        Assert.That(error, Does.Contain(path));
        Golden.Verify(output, "ReplayStoppedAtAReloadJson");
    }

    /// <summary>
    /// The run's replay with a content reload recorded in it, as a file of its own. No scenario reloads its
    /// content, so the command a host's own reload submits is written in among the recording's orders
    /// through the public writer, in its place by target tick.
    /// </summary>
    private string TheReplayWithAReload(string folder)
    {
        var replay = TheReplayIn(folder);
        var recorded = TheOrdersOf(replay);
        var reload = new RecordedOrder(
            new NamespacedId(ContentReloads.CommandType),
            TheReloadingSlot,
            TheReloadTick,
            TheReloadSequence,
            TheReloadPayload());
        RecordedOrder[] orders =
        [
            .. recorded.Where(order => order.TargetTick <= TheReloadTick),
            reload,
            .. recorded.Where(order => order.TargetTick > TheReloadTick),
        ];
        return _files.WriteBytes("reloaded.erpl", WrittenAgain(replay, orders, replay.Checkpoints));
    }

    // The reload command's payload: which staging of the run it is for, and the fingerprint of the content
    // that staging prepared.
    private static byte[] TheReloadPayload()
    {
        var payload = new ByteWriter(ContentReload.ByteCount);
        ContentReload.Write(payload, new ContentReload(TheFirstStaging, TheReloadedContent));
        return payload.Written.ToArray();
    }

    /// <summary>
    /// What <c>econ replay --json</c> says, field for field, over the replay of a scenario the engine ships:
    /// the engine behaviour it was recorded on, its modules, its seed, how many ticks and checkpoints it
    /// holds, how many were compared, which tick differed and what the playback cost.
    /// </summary>
    [Test]
    public void Replay_WithJson_SaysWhatThePlaybackFoundFieldForField()
    {
        var folder = TheRunOf(Shipped("turn-order.json"));

        ReplayOf(folder, out var output, out _, "--json");

        Golden.Verify(output, "ReplayJson");
    }

    /// <summary>
    /// What <c>econ replay --json</c> says of a replay whose start is a snapshot: the tick the snapshot was
    /// taken at, so a tool reading the summary can tell a recording that begins mid-run from one that begins
    /// at tick 0, and the ticks the recording itself holds rather than every tick its world has run.
    /// </summary>
    [Test]
    public void Replay_WithJsonOfAReplayStartedFromASnapshot_SaysWhichTickItStartsFrom()
    {
        var path = _files.WriteBytes("snapshot-start.erpl", TheReplayStartedFromASnapshot());

        var exitCode = ReplayThe(path, out var output, out var error, "--json");

        var summary = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(summary.GetProperty("pass").GetBoolean(), Is.True);
            Assert.That(summary.GetProperty("startsAtTick").GetInt64(), Is.EqualTo(TheSnapshotTick));
            Assert.That(
                summary.GetProperty("checkpointsCompared").GetInt32(),
                Is.EqualTo(TheTickRecordedTo - TheSnapshotTick));
        });
    }

    // Without the snapshot's tick the line counts the ticks before the snapshot among the ticks the playback
    // compared, which is more ticks than the recording holds and more than any hash was checked over.
    [Test]
    public void Replay_OfAReplayStartedFromASnapshot_CountsTheTicksItRecordedAndNamesTheSnapshotsTick()
    {
        var path = _files.WriteBytes("snapshot-start.erpl", TheReplayStartedFromASnapshot());

        var exitCode = ReplayThe(path, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That((exitCode, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(output, Does.Contain($"snapshot of tick {TheSnapshotTick}"));
            Assert.That(output, Does.Contain($"over {TheTickRecordedTo - TheSnapshotTick} ticks"));
        });
    }

    /// <summary>
    /// A recording made over a snapshot: a world of the engine's diag module run to the snapshot's tick,
    /// snapshotted there, and every tick from there to the end recorded with its hash. No verb records one
    /// today (work/m2-replays/progress.md, T9), so the one a playback is held to is written here, through the
    /// public writer the verb's own recording goes through.
    /// </summary>
    private static byte[] TheReplayStartedFromASnapshot()
    {
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        using var metrics = new MetricSampler(capacity: 1);
        var builder = DiagWorld.BuilderOf(
            [new DiagModule()],
            new FakeClock(Now),
            new Profiler(new FakeClock(Now), capacity: 1),
            metrics,
            log,
            checkpointInterval: EveryTick);
        var world = builder.Build();
        Ran(world, to: TheSnapshotTick);

        using var written = new MemoryStream();
        using (var replay = new ReplayWriter(
            written,
            ReplayWorldInputs.Of(builder),
            [new ReplayModule(DiagWorld.Module, new DiagModule().Version)],
            NoCommandTypes,
            commandLogCopy: null,
            WorldSnapshot.Of(world)))
        {
            for (var tick = TheSnapshotTick; tick < TheTickRecordedTo; tick++)
            {
                world.Advance();
                replay.Checkpoint(tick, world.FinalStateHash());
            }
        }

        return written.ToArray();
    }

    // The ticks before the snapshot, which the recording does not hold: its start is the state they left.
    private static void Ran(World world, int to)
    {
        for (var tick = 0; tick < to; tick++)
        {
            world.Advance();
        }
    }

    private static string Shipped(string file) => Path.Combine(AppContext.BaseDirectory, "scenarios", file);

    /// <summary>
    /// How long a replay's head is: the command log is the first chunk a recording writes, and the kind byte
    /// and length of a chunk stand before its bytes, which for a command log are its own four opening ones.
    /// </summary>
    private static int TheHeadBytesOf(byte[] replay) =>
        replay.AsSpan().IndexOf("ECMD"u8) - sizeof(byte) - sizeof(uint);

    // The recording with the first of its command log's four opening bytes flipped.
    private static byte[] WithADamagedCommandLog(byte[] replay)
    {
        var damaged = replay.ToArray();
        damaged[replay.AsSpan().IndexOf("ECMD"u8)] ^= 1;
        return damaged;
    }

    /// <summary>
    /// The recording with the number of entities its world could hold at once overwritten with one no world
    /// can have. The ten numbers a world is built from are the last of a replay's head, and that one is the
    /// second of them.
    /// </summary>
    private static byte[] WithRoomForNoEntities(byte[] replay)
    {
        var damaged = replay.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(
            damaged.AsSpan(TheHeadBytesOf(replay) - ((WorldInputCount - 1) * sizeof(int))), RoomForNoEntities);
        return damaged;
    }

    private static Replay TheReplayIn(string folder) => TheReplayAt(Path.Combine(folder, ReplayFile));

    private static Replay TheReplayAt(string path)
    {
        using var file = File.OpenRead(path);
        return Replay.ReadFrom(file, new ReplayReadLimits());
    }

    // The hash of every checkpoint of the run, as its report wrote them, in the order the run took them.
    private static string[] TheHashTrailIn(string folder)
    {
        var report = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, "report.json"))).RootElement;
        return
        [
            .. report.GetProperty("hashTrail").EnumerateArray()
                .Select(checkpoint => checkpoint.GetProperty("hash").GetString()!),
        ];
    }

    // Every word of what was said that is a hash as the engine writes one, so a message is held to naming
    // both of them and no more.
    private static string[] TheHashesIn(string said) =>
        [
            .. said.Split(' ', '\n', '\r', ',', '.')
                .Where(word => word.Length == ReportJson.HexDigitsOfAHash && word.All(char.IsAsciiHexDigitLower)),
        ];

    /// <summary>
    /// The replay again with its first order carrying another mark: every order of the recording recorded
    /// afresh and every checkpoint it took written as it was, so the one byte is the only difference.
    /// </summary>
    private static byte[] WithAnotherFirstMark(Replay replay)
    {
        var orders = TheOrdersOf(replay);
        orders[0].Payload[0] = AnotherMark;
        return WrittenAgain(replay, orders, replay.Checkpoints);
    }

    /// <summary>
    /// The replay again with its last checkpoint written twice: a playback compares the checkpoint of a tick
    /// once, so the copy stands at no tick the playback's world hashes, and a playback that walked past it in
    /// silence has not played the whole recording back.
    /// </summary>
    private static byte[] WithItsLastCheckpointTwice(Replay replay) =>
        WrittenAgain(replay, TheOrdersOf(replay), [.. replay.Checkpoints, replay.Checkpoints[^1]]);

    // The replay written afresh from these orders and these checkpoints: every other input is the recording's
    // own, so what the caller changed is the only difference.
    private static byte[] WrittenAgain(
        Replay replay, RecordedOrder[] orders, IReadOnlyList<ReplayCheckpoint> checkpoints)
    {
        using var changed = new MemoryStream();
        using (var writer = new ReplayWriter(
            changed, replay.WorldInputs, replay.Modules, TheCommandTypesOf(replay), commandLogCopy: null))
        {
            foreach (var order in orders)
            {
                writer.CommandLog.Record(
                    new Command(order.Type, order.PlayerSlot, order.TargetTick, order.Sequence, order.Payload));
            }

            writer.Flush();
            foreach (var checkpoint in checkpoints)
            {
                writer.Checkpoint(checkpoint.Tick, checkpoint.Hash);
            }
        }

        return changed.ToArray();
    }

    private static RecordedOrder[] TheOrdersOf(Replay replay)
    {
        var reader = new CommandLogReader(replay.CommandLog.Span);
        var orders = new List<RecordedOrder>();
        while (reader.TryReadNext(out var command))
        {
            orders.Add(new RecordedOrder(
                command.Type,
                command.PlayerSlot,
                command.TargetTick,
                command.Sequence,
                command.Payload.ToArray()));
        }

        return [.. orders];
    }

    private static NamespacedId[] TheCommandTypesOf(Replay replay) =>
        [.. new CommandLogReader(replay.CommandLog.Span).CommandTypes];

    // A scenario of the module that throws on one tick, with a checkpoint every tick, so a playback of it
    // compares the ticks before the one that throws.
    private static string ThrowingScenario =>
        $$"""
        {
          "formatVersion": 2,
          "name": "test:replay-back",
          "modules": [{ "id": "{{ThrowingModule.Named}}", "version": "1.0.0" }],
          "seed": 7,
          "ticks": 6,
          "settings": { "checkpointInterval": 1 },
          "assertions": []
        }
        """;

    private string TheRunOf(string path) => TheRunOf(path, ModuleCatalog.OfTheEngine, OneThread);

    private string TheRunOn(string path, string threads) => TheRunOf(path, ModuleCatalog.OfTheEngine, threads);

    private string TheRunOf(string path, ModuleCatalog catalog) => TheRunOf(path, catalog, OneThread);

    private string TheRunOf(string path, ModuleCatalog catalog, string threads)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", threads],
            output,
            error,
            new FakeClock(Now),
            catalog);
        Assert.That(
            (exitCode, error.ToString()),
            Is.EqualTo((Ok, string.Empty)),
            "the recording a playback is held to has to be a run that happened");
        return _runs.Runs()[0];
    }

    // The folder of a run that ended in a failure: it still holds the replay of the ticks it reached, and
    // that is the recording a playback of a run nobody wants to repeat is held to.
    private string TheFailedRunOf(string path, ModuleCatalog catalog)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", OneThread],
            output,
            error,
            new FakeClock(Now),
            catalog);
        Assert.That(exitCode, Is.EqualTo(EngineError), "the recording here has to be the one a failed run left");
        return _runs.Runs()[0];
    }

    private static int ReplayOf(string folder, out string output, out string error, params string[] options) =>
        ReplayThe(Path.Combine(folder, ReplayFile), ModuleCatalog.OfTheEngine, OneThread, out output, out error, options);

    private static int ReplayOn(
        string folder, string threads, out string output, out string error, params string[] options) =>
        ReplayThe(Path.Combine(folder, ReplayFile), ModuleCatalog.OfTheEngine, threads, out output, out error, options);

    private static int ReplayOf(
        string folder, ModuleCatalog catalog, out string output, out string error, params string[] options) =>
        ReplayThe(Path.Combine(folder, ReplayFile), catalog, OneThread, out output, out error, options);

    private static int ReplayThe(string path, out string output, out string error, params string[] options) =>
        ReplayThe(path, ModuleCatalog.OfTheEngine, OneThread, out output, out error, options);

    private static int ReplayThe(
        string path,
        ModuleCatalog catalog,
        string threads,
        out string output,
        out string error,
        params string[] options)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["replay", path, "--threads", threads, .. options],
            written,
            problems,
            new FakeClock(Now),
            catalog);
        output = written.ToString();
        error = problems.ToString();
        return exitCode;
    }

    private readonly record struct RecordedOrder(
        NamespacedId Type, int PlayerSlot, long TargetTick, long Sequence, byte[] Payload);
}
