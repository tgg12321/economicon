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
            [new FingerprintedModule(RecordedRuns.TradeId, new ModuleVersion(1, 0, 0))],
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
}
