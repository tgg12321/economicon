// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;
using TestMod.Authority;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A mod of the authority tier holding decimal state, reached through the public module API alone: its grid
/// of ice depths and its melt rate are listed as the decimal stores a single-machine world may hold, they
/// come back from a snapshot with the hashes they went in with, and the run that wrote them is the same run
/// twice over, on either thread count and through a recording (work/m2-tier-a-stores/goal.md, "A mod can
/// build on it"; .claude/rules/determinism.md, tier A).
/// </summary>
public class AuthorityModDecimalTests
{
    /// <summary>Enough ticks that the glaciers have been spawned and both kinds of state written again.</summary>
    private const int FewTicks = 4;

    /// <summary>How often the recorded run checkpoints: often enough that a short run has several.</summary>
    private const int CheckpointInterval = 2;

    /// <summary>How many checkpoints such a run holds: one every interval, and one on its last tick.</summary>
    private const int Checkpoints = (FewTicks / CheckpointInterval) + 1;

    private const int OneThread = 1;
    private const int EightThreads = 8;

    private static readonly ReplayModule[] TheModsModule =
        [new(ThawModule.ModuleId, new ModuleVersion(1, 0, 0))];

    /// <summary>
    /// The hash the mod's world ends on, recorded. Its melt goes through every <c>double</c> function the
    /// engine's decimal maths offers, so a call dropped from that chain, or one that answers differently on a
    /// machine or a build, moves this number and turns the test red there. Only a task that means to change
    /// the mod's melt records it again.
    /// </summary>
    private const ulong TheHashAThawEndsOn = 0xB6F0_65DB_243A_ADDA;

    [Test]
    public void StoresOfDecimalNumbers_OfTheModsWorld_ListsItsIceGridAndItsMeltRate()
    {
        using var host = new SnapshotHost();
        var world = Thawed(host);

        Assert.That(
            world.StoresOfDecimalNumbers.ToArray(),
            Is.EqualTo(new[] { ThawModule.IceId, ThawModule.MeltRateId }));
    }

    [Test]
    public void RestoreInto_AWorldOfTheModsDecimalState_GivesEveryStoreTheSavedWorldsHash()
    {
        using var saving = new SnapshotHost();
        var saved = Thawed(saving);
        var snapshot = WorldSnapshot.Of(saved);
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new ThawModule());

        snapshot.RestoreInto(loaded);

        Assert.Multiple(() =>
        {
            Assert.That(
                WorldLook.HashesOfTheStores(loaded),
                Is.EqualTo(WorldLook.HashesOfTheStores(saved)),
                "every store's hash");
            Assert.That(
                WorldLook.HexOfTheStores(loaded), Is.EqualTo(WorldLook.HexOfTheStores(saved)), "every store's bytes");
        });
    }

    /// <summary>
    /// What the decimal functions leave behind: the ice and the melt rates the mod's own system wrote, folded
    /// into the one number a run of it ends on. Equal hashes alone would still hold if the system stopped
    /// calling the functions, so this is the test that notices.
    /// </summary>
    [Test]
    public void Advance_TheModsWorld_ReachesTheRecordedHashOfItsMelt()
    {
        using var host = new SnapshotHost();

        var hash = WorldLook.StateHashOf(Thawed(host));

        Assert.That(hash, Is.EqualTo(TheHashAThawEndsOn), $"0x{hash:X16}");
    }

    /// <summary>
    /// The same seed run twice reaches the same state, however many tick workers split the work: a tier A
    /// run is repeatable on the machine that ran it.
    /// </summary>
    [TestCase(OneThread)]
    [TestCase(EightThreads)]
    public void Advance_TheModsWorldTwiceFromOneSeed_GivesEveryStoreTheSameHash(int threads)
    {
        using var first = new SnapshotHost(threads);
        using var again = new SnapshotHost(threads);

        var hashes = WorldLook.HashesOfTheStores(Thawed(first));

        Assert.That(hashes, Is.EqualTo(WorldLook.HashesOfTheStores(Thawed(again))));
    }

    [Test]
    public void Advance_TheModsWorldOnEightThreads_ReachesTheStateOneThreadReaches()
    {
        using var alone = new SnapshotHost(OneThread);
        using var split = new SnapshotHost(EightThreads);

        var hashes = WorldLook.HashesOfTheStores(Thawed(alone));

        Assert.That(hashes, Is.EqualTo(WorldLook.HashesOfTheStores(Thawed(split))));
    }

    /// <summary>
    /// The mod's run recorded and played back: every checkpoint of the recording reached again, with no
    /// difference, which is the rule a replay of decimal state is held to.
    /// </summary>
    [TestCase(OneThread)]
    [TestCase(EightThreads)]
    public void PlayToTheEnd_OfARecordingOfTheModsWorld_ReachesEveryRecordedHash(int threads)
    {
        var recorded = TheRecordingOfAThaw(threads, out var finalHash);
        using var host = new SnapshotHost(threads, CheckpointInterval);

        var playback = ReplayedRun.Of(recorded, TheModsThawModule, RecordedRuns.HostOf(host));
        playback.PlayToTheEnd();

        Assert.Multiple(() =>
        {
            Assert.That(playback.FirstDifference, Is.Null, "the first checkpoint the playback missed");
            Assert.That(playback.CheckpointsCompared, Is.EqualTo(Checkpoints));
            Assert.That(playback.LastPlayedHash, Is.EqualTo(finalHash));
        });
    }

    private static IModule? TheModsThawModule(NamespacedId id) => id == ThawModule.ModuleId ? new ThawModule() : null;

    // A world of the mod's module alone, run far enough that its glaciers exist and have melted a few times.
    private static World Thawed(SnapshotHost host)
    {
        var world = host.Build(new ThawModule());
        for (var tick = 0; tick < FewTicks; tick++)
        {
            world.Advance();
        }

        return world;
    }

    // The same run recorded on its checkpoints, which a playback is held to, and the hash it ended on.
    private static Replay TheRecordingOfAThaw(int threads, out ulong finalHash)
    {
        using var host = new SnapshotHost(threads, CheckpointInterval);
        var builder = host.Builder(new ThawModule());
        var world = builder.Build();
        using var written = new MemoryStream();
        using (var replay = new ReplayWriter(
            written, ReplayWorldInputs.Of(builder), TheModsModule, commandTypes: [], commandLogCopy: null))
        {
            for (var tick = 0; tick < FewTicks; tick++)
            {
                world.Advance();
                if (tick % CheckpointInterval == 0)
                {
                    replay.Checkpoint(tick, world.FinalStateHash());
                }
                else if (tick == FewTicks - 1)
                {
                    replay.Checkpoint(tick, world.StateHashNow());
                }
            }
        }

        finalHash = world.StateHashNow();
        using var read = new MemoryStream(written.ToArray());
        return Replay.ReadFrom(read, new ReplayReadLimits());
    }
}
