// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace SampleScene.Run.Tests;

/// <summary>
/// The recording a scrubbing run of the sample makes of itself and plays back: written into the run folder
/// the line named, read back from there, and taken to any tick of it with the world standing on the hash the
/// recording holds for that tick (work/m5-replay-scrubber/plan.json, T7). No window and no graphics card is
/// in any of it: the recording and the playback are the simulation side of a scrubbing run, and what the
/// panel does with them is driven by widget ID over a run that serves control.
/// </summary>
[TestFixture]
internal sealed class TheRecordingTheSampleScrubsTests
{
    /// <summary>A tick of the recording past the one its recorded command lands on, to jump forward to.</summary>
    private const long AheadOfTheCommand = TheRecordingTheSampleScrubs.TicksRecorded - 1;

    /// <summary>And one behind it, to jump back to, which plays the recording again from its first tick.</summary>
    private const long BehindTheCommand = 2;

    private PackSet _packs = null!;
    private SceneContent _content = null!;
    private JsonLinesLog _log = null!;
    private JobScheduler _jobs = null!;
    private string _folder = null!;

    /// <summary>
    /// The sample's own packs and the defs and rules they compile to, read once: every case here records the
    /// same world, and reading the packs is the slowest part of doing so.
    /// </summary>
    [OneTimeSetUp]
    public void ReadTheSamplesPacks()
    {
        _packs = SampleSceneRun.OpenPacks(
            modded: false, SampleSceneRun.BesideTheProgram, inModDevelopment: false);
        var modules = SampleSceneRun.TheModulesItsPacksAreReadWith;
        var defTypes = ModuleDefTypes.Of(modules);
        var load = ContentLoad.Of(_packs, defTypes, ModuleRuleValues.Of(modules));
        Assert.That(load.Ok, Is.True, string.Join("; ", load.Errors.Select(error => error.Message)));

        // The fingerprint of a load with no pack named: a recording and the playback of it are held to the
        // same one here, and what a fingerprint of the real load holds is the program's own to write.
        _content = new SceneContent(load.Database!, load.Rules, ContentFingerprint.OfNoPacks([]));
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _jobs = new JobScheduler(1);
    }

    [OneTimeTearDown]
    public void LetThePacksGo()
    {
        _jobs.Dispose();
        _log.Dispose();
        _packs.Dispose();
    }

    [SetUp]
    public void NameARunFolder() =>
        _folder = Path.Combine(Path.GetTempPath(), "sample-scrub-" + Path.GetRandomFileName());

    [TearDown]
    public void RemoveTheRunFolder()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void RecordTheRun_IntoARunFolder_WritesTheRecordingAndItsCommandLogUnderTheNamesARunFolderHolds()
    {
        using var scrubbed = this.RecordedAndOpened();

        Assert.Multiple(() =>
        {
            Assert.That(
                File.Exists(Path.Combine(_folder, TheRecordingTheSampleScrubs.RecordingFile)),
                Is.True,
                "the recording itself");
            Assert.That(
                File.Exists(Path.Combine(_folder, TheRecordingTheSampleScrubs.CommandLogFile)),
                Is.True,
                "and the commands its ticks applied, beside it as a run folder holds them");
            Assert.That(
                scrubbed.LastTick,
                Is.EqualTo(TheRecordingTheSampleScrubs.TicksRecorded - 1),
                "the playback opened it and holds every tick it recorded");
        });
    }

    [Test]
    public void AJumpToATickOfTheRecording_StandsThereWithTheHashTheRecordingHoldsForIt()
    {
        using var scrubbed = this.RecordedAndOpened();

        var hash = JumpedTo(scrubbed, AheadOfTheCommand);

        Assert.That(hash, Is.EqualTo(TheRecordedHashAt(AheadOfTheCommand)));
    }

    [Test]
    public void AJumpBehindWhereThePlaybackStands_PlaysTheRecordingAgainAndStandsOnItsHashThere()
    {
        using var scrubbed = this.RecordedAndOpened();
        _ = JumpedTo(scrubbed, AheadOfTheCommand);

        var hash = JumpedTo(scrubbed, BehindTheCommand);

        Assert.Multiple(() =>
        {
            Assert.That(hash, Is.EqualTo(TheRecordedHashAt(BehindTheCommand)));
            Assert.That(
                hash,
                Is.Not.EqualTo(TheRecordedHashAt(AheadOfTheCommand)),
                "the recorded command left the two ticks' worlds different, so the jump really went back");
        });
    }

    /// <summary>
    /// What the scrubber panel reads off the run every frame, which is what the run reports with no window
    /// open: the recording it opened, where it stands and where it is going.
    /// </summary>
    [Test]
    public void Report_AfterAJump_SaysWhichRecordingIsOpenAndWhereThePlaybackStands()
    {
        using var scrubbed = this.RecordedAndOpened();
        _ = JumpedTo(scrubbed, AheadOfTheCommand);

        var report = scrubbed.Report;

        Assert.Multiple(() =>
        {
            Assert.That(report.Recording, Is.EqualTo(_folder), "the run folder its recording was read from");
            Assert.That(report.Tick, Is.EqualTo(AheadOfTheCommand), "the tick it stands at");
            Assert.That(report.GoingTo, Is.EqualTo(AheadOfTheCommand), "the tick it was going to");
            Assert.That(report.Jumping, Is.False, "with the jump carried");
            Assert.That(report.Stopped, Is.Null, "and nothing stopped it");
            Assert.That(report.Refusal, Is.Null, "and nothing refused");
        });
    }

    /// <summary>
    /// A developer types a run folder into the panel, which is untrusted text: a folder holding no recording
    /// is answered with the path that was looked for, and the playback keeps the recording it had.
    /// </summary>
    [Test]
    public void OpenTheRecordingNamed_AFolderHoldingNoRecording_IsRefusedNamingThePathItLookedFor()
    {
        using var scrubbed = this.RecordedAndOpened();
        var empty = Path.Combine(_folder, "nothing-of-the-kind");
        var answer = new char[Economicon.DevTools.ToolsScreen.MostCharactersALineHolds];

        var written = scrubbed.OpenTheRecordingNamed(empty, answer);

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.GreaterThan(0), "a refusal was written for the panel to show");
            Assert.That(new string(answer, 0, written), Does.Contain(empty), "naming the path");
            Assert.That(
                scrubbed.LastTick,
                Is.EqualTo(TheRecordingTheSampleScrubs.TicksRecorded - 1),
                "and the recording that was open is still open");
            Assert.That(scrubbed.Report.Refusal, Does.Contain(empty), "which the run reports as well");
        });
    }

    /// <summary>
    /// The path comes off the command line, so a run that cannot write its recording there says so with the
    /// path and with how the program is called, which is all the owner has to go on.
    /// </summary>
    [Test]
    public void RecordTheRun_WhereTheRecordingCannotBeWritten_IsRefusedWithThePathAndTheUsage()
    {
        var file = Path.Combine(_folder, "a-file-and-not-a-folder");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(file, "not a run folder");
        var inside = Path.Combine(file, "runs");

        var refused = Assert.Throws<InvalidOperationException>(() =>
        {
            using var scrubbed = new TheRecordingTheSampleScrubs(inside, _log);
            scrubbed.RecordTheRun(_content, SampleSceneArguments.DefaultSeed);
        });

        Assert.That(
            refused!.Message,
            Does.Contain(inside).And.Contains(SampleSceneArguments.Usage));
    }

    // The recording the run makes of itself, written into this test's own run folder and opened on a
    // playback, which is what a scrubbing run has before its panel is touched. The scene is subscribed to
    // nothing here: what a view does with each world a playback builds is drawn, and nothing is drawn here.
    private TheRecordingTheSampleScrubs RecordedAndOpened()
    {
        var scrubbed = new TheRecordingTheSampleScrubs(_folder, _log);
        try
        {
            scrubbed.RecordTheRun(_content, SampleSceneArguments.DefaultSeed);
            _ = scrubbed.PlayItOn(_jobs, static _ => { });
            return scrubbed;
        }
        catch
        {
            scrubbed.Dispose();
            throw;
        }
    }

    // A jump the test waits out, which a frame never does, and the hash of the world it landed on.
    private static ulong JumpedTo(TheRecordingTheSampleScrubs scrubbed, long tick)
    {
        scrubbed.JumpTo(tick);
        scrubbed.WaitUntilItStands();
        Assert.That(scrubbed.Tick, Is.EqualTo(tick), scrubbed.Report.Stopped ?? "the playback stands there");
        return scrubbed.StateHashNow();
    }

    // What the recording itself says the state was after that tick, read back off the file the run wrote.
    private ulong TheRecordedHashAt(long tick)
    {
        using var file = File.OpenRead(
            Path.Combine(_folder, TheRecordingTheSampleScrubs.RecordingFile));
        var recorded = Replay.ReadFrom(file, new ReplayReadLimits());
        return recorded.Checkpoints.Single(checkpoint => checkpoint.Tick == tick).Hash;
    }
}
