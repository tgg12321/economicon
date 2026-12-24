// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

/// <summary>
/// Replays over scenario packs require the recording's content and compiled rules. A playback over other
/// content is refused before any tick runs.
/// </summary>
public class ScenarioPackReplayTests
{
    private const int Ok = 0;
    private const int ContentFaults = 1;
    // What a replay refused over content the playback did not load leaves the shell (design section 9).
    private const int OverOtherContent = 3;
    // What a file the reader refuses as a replay at all leaves the shell.
    private const int CannotReadTheFile = 2;
    // What a run whose claim did not hold leaves the shell (design section 9).
    private const int ScenarioFailed = 1;

    // A count the sample pack's shelf never holds, so a run claiming it fails on the claim and not on a rule.
    private const int NotWhatThePackShelves = DefsOfTheSamplePack + 1;

    // The bundle a failing run leaves beside its report, as the engine names the file.
    private const string TheBundleFile = "failure.ebun";

    // The ID the sample base pack's manifest declares, which a refusal over it names it by.
    private const string ThePackOfTheRun = "sample";
    private const string OneThread = "1";
    private const string ReplayFile = "replay.erpl";
    private const int Ticks = 6;

    // How many defs the sample base pack holds, and what the thing the shelf module reads out counts.
    private const int DefsOfTheSamplePack = 10;
    private const int CountOfTheThing = 2;

    // A playback keeps the latest tick's samples alone: nothing here reads a trail of them.
    private const int TheLatestTickAlone = 1;

    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private static readonly ModuleCatalog Catalog =
        new(() => new SampleModule(), () => new ShelfModule(), () => new EngineDefsModule());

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

    // What a playback is held to: a run over no pack records no content, and a run over the sample pack
    // records what that pack came to, so a refusal has both numbers to name.
    [TestCase(true, DefsOfTheSamplePack)]
    [TestCase(false, 0)]
    public void Run_LeavesAReplayRecordingHowManyDefsItsWorldRead(bool overThePack, int defs)
    {
        var replay = TheReplayOfARun(overThePack);

        Assert.That(replay.WorldInputs.DefCount, Is.EqualTo(defs));
    }

    /// <summary>
    /// The run a pack's defs decided, played again over that same pack: every checkpoint the recording holds
    /// is reached and none differs. Without the content the playback's world reads an empty database, so the
    /// shelf module shelves zeroes where the run shelved the pack's numbers and the first checkpoint differs.
    /// </summary>
    [Test]
    public void Replay_OfARunOverAPack_WithThatPacksContent_ReachesEveryCheckpoint()
    {
        var replay = TheReplayOfARun(overThePack: true);
        using var playback = new Playback();

        var loaded = TheContentOfTheSamplePack();
        var played = ReplayedRun.Of(replay, Catalog.New, playback.With(loaded.World, loaded.Fingerprint));
        played.PlayToTheEnd();

        Assert.Multiple(() =>
        {
            Assert.That(replay.Checkpoints, Is.Not.Empty, "there is something to hold the playback to");
            Assert.That(played.FirstDifference, Is.Null, "the first checkpoint that differs");
            Assert.That(played.CheckpointsCompared, Is.EqualTo(replay.Checkpoints.Count), "compared");
        });
    }

    /// <summary>
    /// A tool that loads nothing but the replay - <c>econ replay</c> is one - brings no content, and a
    /// recording over a pack means nothing without it: it is refused before a world is built, naming the
    /// pack the recording read and that the playback has it not, as a recording of another engine version
    /// is. The recording names its packs, so the refusal names them rather than counting defs.
    /// </summary>
    [Test]
    public void Replay_OfARunOverAPack_WithNoContent_RefusesNamingThePackItHasNot()
    {
        var replay = TheReplayOfARun(overThePack: true);
        using var playback = new Playback();

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(
            () => ReplayedRun.Of(replay, Catalog.New, playback.WithNoContent()));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.What, Is.EqualTo("the pack list"), "what differs");
            Assert.That(refused.Recorded, Does.Contain(ThePackOfTheRun), "the pack the replay records");
            Assert.That(refused.Here, Does.Contain("missing"), "that the playback has it not");
            Assert.That(refused.OverOtherContent, Is.True, "the content, not the binary");
            Assert.That(refused.Message, Does.Contain(ThePackOfTheRun).And.Contain("content"));
        });
    }

    // The other way round, which is a host that loaded a pack the recording never read: refused the same
    // way, because a world of more defs is not the world that was recorded either.
    [Test]
    public void Replay_OfARunOverNoPack_WithContent_RefusesNamingBothCounts()
    {
        var replay = TheReplayOfARun(overThePack: false);
        using var playback = new Playback();

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(
            () => ReplayedRun.Of(replay, Catalog.New, playback.With(TheContentOfTheSamplePack().World)));

        Assert.That(refused!.Recorded, Is.EqualTo("0"), "the defs the replay records");
        Assert.That(refused.Here, Is.EqualTo("10"), "the defs the playback has");
    }

    // A run over no pack is what every scenario of the format before packs is, and it still plays back on a
    // host that brings no content: the check added for content refuses nothing that was passing.
    [Test]
    public void Replay_OfARunOverNoPack_WithNoContent_ReachesEveryCheckpoint()
    {
        var replay = TheReplayOfARun(overThePack: false);
        using var playback = new Playback();

        var played = ReplayedRun.Of(replay, Catalog.New, playback.WithNoContent());
        played.PlayToTheEnd();

        Assert.Multiple(() =>
        {
            Assert.That(replay.Checkpoints, Is.Not.Empty);
            Assert.That(played.FirstDifference, Is.Null, "the first checkpoint that differs");
        });
    }

    /// <summary>
    /// The verb a player reaches for. <c>econ replay</c> loads nothing but the file it is handed, so the
    /// packs the run's world was built from are named on its command line; given them, the playback reaches
    /// every checkpoint the recording holds and no hash differs, which is the run's own trail again.
    /// </summary>
    [Test]
    public void Replay_OfARunOverAPack_GivenThatPack_ReachesEveryCheckpointWithNoHashDiffering()
    {
        var recording = TheRecordingOfARun(overThePack: true);
        var checkpoints = TheReplayIn(recording).Checkpoints.Count;

        var code = TheVerb(
            ["replay", recording, "--pack", BasePack.Folder, "--threads", OneThread, "--json"],
            out var output,
            out var error);

        var played = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That((code, error), Is.EqualTo((Ok, string.Empty)));
            Assert.That(played.GetProperty("pass").GetBoolean(), Is.True, "the playback held");
            Assert.That(checkpoints, Is.GreaterThan(0), "there is a trail to hold it to");
            Assert.That(
                played.GetProperty("checkpointsCompared").GetInt32(),
                Is.EqualTo(checkpoints),
                "every checkpoint the recording holds was compared");
            Assert.That(played.GetProperty("firstDifferingTick").ValueKind, Is.EqualTo(JsonValueKind.Null));
        });
    }

    // The same recording with no pack named: refused before a world is built, naming the pack the run read
    // and that the playback has it not, rather than quietly computing another run and reporting the
    // difference as a failed comparison. A playback over other content leaves the engine's own code.
    [Test]
    public void Replay_OfARunOverAPack_GivenNoPack_RefusesNamingThePackItHasNot()
    {
        var recording = TheRecordingOfARun(overThePack: true);

        var code = TheVerb(
            ["replay", recording, "--threads", OneThread, "--json"], out var output, out var error);

        var refusal = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(OverOtherContent));
            Assert.That(error, Does.Contain(ThePackOfTheRun), "what differs is said to a person too");
            Assert.That(refusal.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(refusal.GetProperty("what").GetString(), Is.EqualTo("the pack list"));
            Assert.That(
                refusal.GetProperty("recorded").GetString(), Does.Contain(ThePackOfTheRun), "the run's pack");
            Assert.That(refusal.GetProperty("here").GetString(), Does.Contain("missing"), "the playback's");
        });
    }

    // The bug this catches: a run over packs whose claim fails making its failure bundle out of its own
    // replay with none of the content it ran over named, so the playback that bundle is built from is
    // refused as recorded elsewhere - and the verb leaves a stack trace where the claim it failed should be.
    [Test]
    public void Run_OverAPackWhoseClaimFails_BundlesTheFailure_AndSaysNoMoreThanTheClaim()
    {
        var path = _scenarios.Write(ShelfScenario(overThePack: true, shelved: NotWhatThePackShelves));

        var code = TheVerb(
            ["run", path, "--runs", _runs.Path, "--threads", OneThread], out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ScenarioFailed), error);
            Assert.That(error, Does.Not.Contain("   at Economicon."), "a stack trace is not an error message");
            Assert.That(output, Does.Contain("shelf:stock/0/0"), "the claim that failed");
            Assert.That(
                File.Exists(Path.Combine(_runs.Runs()[0], TheBundleFile)),
                "the run left no bundle of the failure");
        });
    }

    // A pack that is no pack is the command line's fault and is said as one, with the fault's own stage,
    // pack and file, before anything is played back.
    [Test]
    public void Replay_GivenAFolderThatIsNoPack_SaysTheFaultAndReadsNoContent()
    {
        var recording = TheRecordingOfARun(overThePack: true);

        var code = TheVerb(
            ["replay", recording, "--pack", _scenarios.Path, "--threads", OneThread],
            out _,
            out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ContentFaults));
            Assert.That(error, Does.Contain("so no content was read"));
        });
    }

    // A replay head naming one pack twice is a file no run wrote: the verb says so with the path and the
    // reason, and the shell sees the code for a file it cannot read, never a stack trace.
    [Test]
    public void Replay_OfAFileNamingOnePackTwice_SaysSoWithThePathAndDoesNotCrash()
    {
        var path = TheRecordingWithItsPackNamedTwice();

        var code = TheVerb(
            ["replay", path, "--pack", BasePack.Folder, "--threads", OneThread], out _, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(CannotReadTheFile));
            Assert.That(error, Does.Contain(path).And.Contain(ThePackOfTheRun).And.Contain("twice"));
            Assert.That(error, Does.Not.Contain("   at Economicon."), "a stack trace is not an error message");
        });
    }

    // The other side of the same input: the packs the playback is given here. The loader refuses two packs
    // of one name, so the duplicate never reaches the fingerprint comparison from this side either.
    [Test]
    public void Replay_OverAPackHandedInTwice_SaysTheFaultAndReadsNoContent()
    {
        var recording = TheRecordingOfARun(overThePack: true);

        var code = TheVerb(
            ["replay", recording, "--pack", BasePack.Folder, "--pack", BasePack.Folder, "--threads", OneThread],
            out _,
            out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ContentFaults));
            Assert.That(error, Does.Contain(ThePackOfTheRun).And.Contain("duplicate-pack-id"));
        });
    }

    private static Replay TheReplayIn(string path)
    {
        using var file = File.OpenRead(path);
        return Replay.ReadFrom(file, new ReplayReadLimits());
    }

    // The content the run was built from, loaded the way the run loaded it: the same packs through the same
    // public call, so a test never builds a database a scenario could not.
    private static (ScenarioWorldContent World, ContentFingerprint Fingerprint) TheContentOfTheSamplePack()
    {
        var read = ScenarioContent.LoadedFrom(
            [BasePack.Folder], Catalog.DefTypes(), Catalog.RuleValues(), []);
        return read is { Defs: { } defs, Fingerprint: { } fingerprint }
            ? (new ScenarioWorldContent(defs, read.Rules), fingerprint)
            : throw new InvalidOperationException(string.Join("; ", read.Faults));
    }

    // One pack named in the JSON of a scenario file, where the separators of this machine are not the
    // escape JSON reads a backslash as.
    private static string Named(string pack) =>
        FormattableString.Invariant($"\"{pack.Replace('\\', '/')}\"");

    private static string ShelfScenario(bool overThePack, int shelved = -1) =>
        $$"""
        {
          "formatVersion": 3,
          "name": "test:shelf-replay",
          {{(overThePack ? $"\"packs\": [{Named(BasePack.Folder)}]," : "")}}
          "modules": [
            { "id": "sample:base", "version": "1.0.0" },
            { "id": "shelf:mod", "version": "1.0.0" },
            { "id": "engine:defs", "version": "1.0.0" }
          ],
          "seed": 5,
          "ticks": {{Ticks}},
          "settings": { "checkpointInterval": 2 },
          "assertions": [
            { "select": "shelf:stock/0/0", "expected": {{(shelved >= 0 ? shelved : overThePack ? DefsOfTheSamplePack : 0)}} },
            { "select": "shelf:stock/0/1", "expected": {{(overThePack ? CountOfTheThing : 0)}} }
          ]
        }
        """;

    private Replay TheReplayOfARun(bool overThePack)
    {
        using var file = File.OpenRead(TheRecordingOfARun(overThePack));
        return Replay.ReadFrom(file, new ReplayReadLimits());
    }

    // The replay file a run of the shelf scenario left behind, which is the file econ replay is handed.
    private string TheRecordingOfARun(bool overThePack)
    {
        var path = _scenarios.Write(ShelfScenario(overThePack));
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var exitCode = Program.Run(
            ["run", path, "--runs", _runs.Path, "--threads", OneThread],
            written, problems, new FakeClock(Now), Catalog);
        Assert.That((exitCode, problems.ToString()), Is.EqualTo((Ok, string.Empty)), "the recorded run");

        return Path.Combine(_runs.Runs()[0], ReplayFile);
    }

    // A recording of a real run, written again with its own head except that its pack list names its one
    // pack twice: the file a hostile or broken writer would leave, built through the writer a run uses.
    private string TheRecordingWithItsPackNamedTwice()
    {
        var recorded = TheReplayOfARun(overThePack: true);
        var pack = recorded.Content.Packs[0];
        var folder = Directory.CreateDirectory(Path.Combine(_runs.Path, "named-twice"));
        var path = Path.Combine(folder.FullName, ReplayFile);
        using (var file = File.Create(path))
        using (new ReplayWriter(
            file,
            recorded.WorldInputs,
            recorded.Modules,
            [],
            commandLogCopy: null,
            start: null,
            ContentFingerprint.Of([pack, pack], [], [], recorded.Content.ContentHash)))
        {
        }

        return path;
    }

    private static int TheVerb(string[] options, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(options, written, problems, new FakeClock(Now), Catalog);
        output = written.ToString();
        error = problems.ToString();
        return code;
    }

    // Everything a playback needs that a replay does not record, held open for as long as the test plays.
    private sealed class Playback : IDisposable
    {
        private readonly FakeClock _clock = new(Now);
        private readonly JobScheduler _jobs = new(1);
        private readonly JsonLinesLog _log = new(Stream.Null, world: 1, LogLevel.Information);
        private readonly MetricSampler _metrics = new(TheLatestTickAlone);

        public ReplayWorldHost With(ScenarioWorldContent content, ContentFingerprint? fingerprint = null) =>
            Holding(content.Defs, content.Rules, fingerprint);

        // A host that brings no content still brings the catalogue its own modules register, as econ replay
        // does: a module that binds a rule value is refused by a world whose rules know none.
        public ReplayWorldHost WithNoContent() =>
            Holding(defs: null, CompiledRules.None(Catalog.RuleValues()));

        public void Dispose()
        {
            _metrics.Dispose();
            _log.Dispose();
            _jobs.Dispose();
        }

        private ReplayWorldHost Holding(
            DefDatabase? defs, CompiledRules rules, ContentFingerprint? fingerprint = null) =>
            new()
            {
                Time = _clock,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(_clock, TheLatestTickAlone, _jobs.ThreadCount),
                Jobs = _jobs,
                Defs = defs,
                Rules = rules,
                Content = fingerprint,
            };
    }
}
