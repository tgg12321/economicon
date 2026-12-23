// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What a replay records of the content its run read (design section 6): the fingerprint of the load, whose
/// pack list and content hash the head carries and whose module list is the one the head already holds, so
/// a playback knows which packs and which versions of them the recording needs.
/// </summary>
public class ReplayContentTests
{
    /// <summary>A pack the recording was made over, which a playback of it has to have loaded too.</summary>
    internal static readonly FingerprintedPack SamplePack = new("sample", new PackVersion(1, 0, 0));

    private const int Ticks = 4;

    // Some hash over the defs of that pack: what the hash is of is the content system's business, and what
    // the replay does with it is carry it unchanged.
    private const ulong TheHashOfItsDefs = 0x0123_4567_89AB_CDEF;

    /// <summary>The fingerprint of a run over that one pack, on the module these recordings name.</summary>
    internal static ContentFingerprint OfTheSamplePack() =>
        ContentFingerprint.Of(
            [SamplePack],
            [new FingerprintedModule(RecordedRuns.TradeId, new ModuleVersion(1, 0, 0))], [],
            TheHashOfItsDefs);

    [Test]
    public void ReadFrom_ARecordingOverAPack_ReadsBackTheWholeFingerprintTheRunHad()
    {
        var recorded = OfTheSamplePack();

        var replay = RecordedRuns.ReplayOf(Ticks, content: recorded);

        Assert.Multiple(() =>
        {
            Assert.That(replay.Content.Packs, Is.EqualTo(recorded.Packs), "the packs the run loaded");
            Assert.That(replay.Content.ContentHash, Is.EqualTo(TheHashOfItsDefs), "the hash over their defs");
            Assert.That(replay.Content.Modules, Is.EqualTo(recorded.Modules), "the modules, from the head");
            Assert.That(replay.Content.Value, Is.EqualTo(recorded.Value), "the fingerprint as one number");
        });
    }

    // A run that read no pack records the fingerprint of a load with none, so a playback that loaded nothing
    // either agrees with it rather than being refused on a number no recording ever wrote.
    [Test]
    public void ReadFrom_ARecordingOverNoPack_ReadsBackTheFingerprintOfALoadWithNoPack()
    {
        var replay = RecordedRuns.ReplayOf(Ticks);

        Assert.That(
            replay.Content.Value,
            Is.EqualTo(ContentFingerprint.OfNoPacks([RecordedRuns.TheTradeModule(RecordedRuns.TradeId)!]).Value));
    }

    /// <summary>
    /// A recording made over a data mod, played back by a host that loaded nothing: refused before a world
    /// is built, naming the pack the recording needs rather than letting the playback compute another run
    /// over an empty database and report the difference as a failed checkpoint.
    /// </summary>
    [Test]
    public void Of_ARecordingOverAPack_PlayedBackWithoutThatPack_RefusesNamingThePack()
    {
        var recorded = OfTheSamplePack();
        var replay = RecordedRuns.ReplayOf(Ticks, content: recorded);
        using var host = new SnapshotHost();

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(
            () => ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host)));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.What, Is.EqualTo(ContentDifference.ThePackList), "what differs");
            Assert.That(refused.Recorded, Does.Contain(SamplePack.Id).And.Contain("1.0.0"), "the pack");
            Assert.That(refused.Here, Does.Contain("missing"), "that the playback has not loaded it");
            Assert.That(refused.Message, Does.Contain(SamplePack.Id), "the message names the pack");
        });
    }

    // Both fingerprints with their parts, on the refusal and in its message, so a bug report says what each
    // side loaded without the reader loading either (.claude/rules/visibility.md).
    [Test]
    public void Of_ARecordingOverAPack_PlayedBackWithoutThatPack_CarriesBothFingerprintsAndTheirParts()
    {
        var recorded = OfTheSamplePack();
        var replay = RecordedRuns.ReplayOf(Ticks, content: recorded);
        using var host = new SnapshotHost();

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(
            () => ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host)));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.RecordedContent, Is.EqualTo(recorded.WithItsParts()), "what it records");
            Assert.That(refused.ContentHere, Does.Contain("packs: none"), "what the playback loaded");
            Assert.That(
                refused.Message,
                Does.Contain(refused.RecordedContent).And.Contain(refused.ContentHere),
                "the message carries both");
        });
    }

    // The same packs and modules with a def edited inside one of them: nothing a reader can name, so the
    // refusal is the two hashes.
    [Test]
    public void Of_ARecordingPlayedBackOverEditedPacks_RefusesNamingBothContentHashes()
    {
        var replay = RecordedRuns.ReplayOf(Ticks, content: OfTheSamplePack());
        using var host = new SnapshotHost();
        var edited = ContentFingerprint.Of([SamplePack], [], [], TheHashOfItsDefs + 1);

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(() => ReplayedRun.Of(
            replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host) with { Content = edited }));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.What, Is.EqualTo(ContentDifference.TheContentHash), "what differs");
            Assert.That(refused.Recorded, Does.Contain("0123456789ABCDEF"), "the hash it records");
            Assert.That(refused.Here, Does.Contain("0123456789ABCDF0"), "the hash the playback loaded");
        });
    }

    /// <summary>
    /// The content the recording was made over, loaded again: the fingerprints agree, so the playback runs
    /// as it did before any of this and reaches every checkpoint the recording holds.
    /// </summary>
    [Test]
    public void Of_ARecordingOverAPack_PlayedBackOverThatSameContent_ReachesEveryCheckpoint()
    {
        var replay = RecordedRuns.ReplayOf(Ticks, content: OfTheSamplePack());
        using var host = new SnapshotHost();

        var played = ReplayedRun.Of(
            replay,
            RecordedRuns.TheTradeModule,
            RecordedRuns.HostOf(host) with { Content = OfTheSamplePack() });
        played.PlayToTheEnd();

        Assert.Multiple(() =>
        {
            Assert.That(replay.Checkpoints, Is.Not.Empty, "there is something to hold the playback to");
            Assert.That(played.FirstDifference, Is.Null, "the first checkpoint that differs");
            Assert.That(played.CheckpointsCompared, Is.EqualTo(replay.Checkpoints.Count), "compared");
        });
    }

    /// <summary>
    /// A module at another version than the recording ran: refused once, by the module list check and with
    /// its wording, and never a second time as a content difference. The two fingerprints hold the same
    /// module list by construction - the playback's is the replay's own - so the one list a replay records
    /// cannot refuse a playback twice.
    /// </summary>
    [Test]
    public void Of_ARecordingWhoseModuleRanAtAnotherVersion_RefusesOnlyOnTheModuleList()
    {
        var replay = RecordedRuns.ReplayOf(Ticks, content: OfTheSamplePack());
        using var host = new SnapshotHost();

        var refused = Assert.Throws<ReplayRecordedElsewhereException>(() => ReplayedRun.Of(
            replay,
            static _ => new ATradeModuleAtAnotherVersion(),
            RecordedRuns.HostOf(host) with { Content = OfTheSamplePack() }));

        Assert.Multiple(() =>
        {
            Assert.That(refused!.What, Does.Contain("module"), "what differs");
            Assert.That(refused.Recorded, Does.Contain("1.0.0"), "the version the recording ran");
            Assert.That(
                refused.Here,
                Does.Contain(ATradeModuleAtAnotherVersion.TheOtherVersion.ToString()),
                "the version the playback has");
            Assert.That(
                refused.Message,
                Does.Contain(refused.RecordedContent).And.Contain(refused.ContentHere),
                "both fingerprints, as every refusal carries them");
        });
    }
}
