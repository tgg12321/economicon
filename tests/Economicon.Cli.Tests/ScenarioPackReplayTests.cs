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
/// A run over a scenario's packs played again (design section 6, and the pre-review of
/// <c>work/m3-world-content</c>): the defs a world reads decide what its systems compute, so the content is
/// an input of the run as much as its seed is. A replay records how many defs its run held, a playback's
/// host brings the database, and a playback whose content is not the recording's is refused before a tick
/// runs rather than quietly computing another run and reporting the difference as a failure.
/// </summary>
public class ScenarioPackReplayTests
{
    private const int Ok = 0;
    private const int ContentFaults = 1;
    private const int UsageError = 2;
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

        var played = ReplayedRun.Of(replay, Catalog.New, playback.With(TheContentOfTheSamplePack()));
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
    /// recording over a pack means nothing without it: it is refused before a world is built, naming what
    /// the replay records and what the playback has, as a recording of another engine version is.
    /// </summary>
    [Test]
    public void Replay_OfARunOverAPack_WithNoContent_RefusesNamingBothCounts()
    {
        var replay = TheReplayOfARun(overThePack: true);
        using var playback = new Playback();

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(
            () => ReplayedRun.Of(replay, Catalog.New, playback.WithNoContent()));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.What, Is.EqualTo("content"), "what differs");
            Assert.That(refused.Recorded, Is.EqualTo("10"), "the defs the replay records");
            Assert.That(refused.Here, Is.EqualTo("0"), "the defs the playback has");
            Assert.That(refused.Message, Does.Contain("10").And.Contain("content"));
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
            () => ReplayedRun.Of(replay, Catalog.New, playback.With(TheContentOfTheSamplePack())));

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

    // The same recording with no pack named: refused before a world is built, naming both counts, rather
    // than quietly computing another run and reporting the difference as a failed comparison.
    [Test]
    public void Replay_OfARunOverAPack_GivenNoPack_RefusesNamingBothCounts()
    {
        var recording = TheRecordingOfARun(overThePack: true);

        var code = TheVerb(
            ["replay", recording, "--threads", OneThread, "--json"], out var output, out var error);

        var refusal = JsonDocument.Parse(output).RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(UsageError));
            Assert.That(error, Does.Contain("content"), "what differs is said to a person too");
            Assert.That(refusal.GetProperty("pass").GetBoolean(), Is.False);
            Assert.That(refusal.GetProperty("what").GetString(), Is.EqualTo("content"));
            Assert.That(refusal.GetProperty("recorded").GetString(), Is.EqualTo("10"), "the run's defs");
            Assert.That(refusal.GetProperty("here").GetString(), Is.EqualTo("0"), "the playback's");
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

    private static Replay TheReplayIn(string path)
    {
        using var file = File.OpenRead(path);
        return Replay.ReadFrom(file, new ReplayReadLimits());
    }

    // The content the run was built from, loaded the way the run loaded it: the same packs through the same
    // public call, so a test never builds a database a scenario could not.
    private static ScenarioWorldContent TheContentOfTheSamplePack()
    {
        var read = ScenarioContent.LoadedFrom(
            [BasePack.Folder], Catalog.DefTypes(), Catalog.RuleValues());
        return read.Defs is { } defs
            ? new ScenarioWorldContent(defs, read.Rules)
            : throw new InvalidOperationException(string.Join("; ", read.Faults));
    }

    // One pack named in the JSON of a scenario file, where the separators of this machine are not the
    // escape JSON reads a backslash as.
    private static string Named(string pack) =>
        FormattableString.Invariant($"\"{pack.Replace('\\', '/')}\"");

    private static string ShelfScenario(bool overThePack) =>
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
            { "select": "shelf:stock/0/0", "expected": {{(overThePack ? DefsOfTheSamplePack : 0)}} },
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
            written,
            problems,
            new FakeClock(Now),
            Catalog);
        Assert.That((exitCode, problems.ToString()), Is.EqualTo((Ok, string.Empty)), "the recorded run");

        return Path.Combine(_runs.Runs()[0], ReplayFile);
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

        public ReplayWorldHost With(ScenarioWorldContent content) => Holding(content.Defs, content.Rules);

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

        private ReplayWorldHost Holding(DefDatabase? defs, CompiledRules rules) =>
            new()
            {
                Time = _clock,
                Log = _log,
                Metrics = _metrics,
                Profiler = new Profiler(_clock, TheLatestTickAlone, _jobs.ThreadCount),
                Jobs = _jobs,
                Defs = defs,
                Rules = rules,
            };
    }
}
