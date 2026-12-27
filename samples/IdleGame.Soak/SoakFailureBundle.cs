// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Persistence;
using Economicon.Sim;

namespace IdleGame.Soak;

/// <summary>
/// The failure bundle a soak leaves for the first seed whose world broke a rule: the same file a failed
/// <c>econ run</c> leaves beside its report (design section 9), so a red nightly shard hands back something
/// that plays the failure again rather than a line of text about it.
/// </summary>
/// <remarks>
/// The bundle is made by playing the broken seed again, from its own start, with the replay recorded this
/// time: the bots are a function of the world and the seed, so the second pass sends what the first sent and
/// reaches the same tick. A soak whose seeds all played clean pays nothing for this, which is why no pass
/// records a replay as it goes - sixteen seeds of a million ticks would write sixteen replays nobody reads.
/// </remarks>
internal static class SoakFailureBundle
{
    /// <summary>What the bundle is called in the folder the soak was given, as a failed run names it too.</summary>
    public const string File = "failure.ebun";

    /// <summary>
    /// What the replay the bundle is made of is called beside it, as a run's own is. It is kept rather than
    /// held in memory because a seed that broke late holds a million ticks of commands.
    /// </summary>
    public const string ReplayFile = "replay.erpl";

    /// <summary>Why no bundle is left for a soak that was given no folder to write one into.</summary>
    public const string NoFolder =
        "A seed broke a rule, but the soak was given no folder to leave its failure bundle in:"
        + " name one with --reports to get a bundle that plays the failure again.";

    /// <summary>
    /// Writes the bundle of <paramref name="broken"/> into <paramref name="folder"/>, with the replay it is
    /// made of beside it.
    /// </summary>
    /// <param name="folder">The folder the soak reports into, which already holds its report.</param>
    /// <param name="content">The content every seed of the soak was played on.</param>
    /// <param name="modules">The modules every seed's world was built with.</param>
    /// <param name="broken">The row of the seed and bot that broke a rule.</param>
    /// <exception cref="ArgumentException"><paramref name="broken"/> broke no rule.</exception>
    internal static void Write(
        string folder, GameContent content, IModule[] modules, PlayedSeed broken)
    {
        ArgumentNullException.ThrowIfNull(broken);
        if (broken.Broken is not { } failure)
        {
            throw new ArgumentException("That seed broke no rule, so there is nothing to bundle.", nameof(broken));
        }

        using var replayFile = new FileStream(
            Path.Combine(folder, ReplayFile), FileMode.Create, FileAccess.ReadWrite);
        var trail = TheSeedPlayedAgain(replayFile, content, modules, broken, failure, out var before);
        using var bundleFile = new FileStream(Path.Combine(folder, File), FileMode.Create, FileAccess.Write);
        FailureBundleWriter.Write(
            bundleFile,
            new FailureBundleContents
            {
                // What a reader of the bundle has instead of a run folder's name: which seed broke, and
                // which bot was playing it, because one seed is played by each bot in turn.
                RunId = Named(broken),
                Scenario = SoakName,
                Failure = new BundledFailure(
                    BundledFailure.BrokenRule,
                    failure.Tick,
                    failure.Invariant,
                    failure.Source,
                    failure.Module,
                    failure.Message),

                // Every tick, which is what a soak is for, and what the playback has to check on to break
                // the same rule on the same tick.
                CheckInterval = EveryTick,
                TicksRun = broken.TicksPlayed,
                Replay = replayFile,
                Snapshot = before,

                // No log lines: a soak writes its log nowhere, because nothing in a million ticks of one
                // reads what a tick logged (SoakedSeed).
                HashTrail = trail,
            });
    }

    /// <summary>The scenario field of a bundle the soak wrote, which played no scenario file.</summary>
    private const string SoakName = "idle:soak";

    /// <summary>How often a soaked world checks its rules, which the playback is held to.</summary>
    private const int EveryTick = 1;

    /// <summary>
    /// Every how many ticks the world this pass plays hashes the whole of itself, and so every how many a
    /// hash goes into the replay. Not the every tick a soaked world reports its figures from: a hash costs
    /// 21 bytes in the replay and another 21 in the bundle's own trail, which over a million-tick seed is 42
    /// MB against the 64 MiB a replay may be read at (<see cref="ReplayReadLimits.MaxReplayBytes"/>). How
    /// often a world hashes itself changes nothing it computes, and the bundle test plays the bundle back to
    /// the same broken rule on the same tick, which is the proof of that. Measured at 20,000 ticks: the
    /// greedy bot's replay came to 22.6 bytes a tick at every tick and 1.7 at this, the random bot's to 58.8
    /// and 37.8 (progress.md, T6).
    /// </summary>
    private const int CheckpointsEvery = 1_000;

    // The seed played again with its replay recorded, giving the checkpoints that replay holds and the world
    // as it stood before the tick that broke.
    private static ReplayCheckpoint[] TheSeedPlayedAgain(
        FileStream replayFile,
        GameContent content,
        IModule[] modules,
        PlayedSeed broken,
        BrokenRule failure,
        out WorldSnapshot before)
    {
        using var seed = new SoakedSeed(content, modules, broken.Seed, CheckpointsEvery);
        var named = new ReplayModule[modules.Length];
        for (var order = 0; order < modules.Length; order++)
        {
            named[order] = new ReplayModule(modules[order].Id, modules[order].Version);
        }

        using (var replay = new ReplayWriter(
            replayFile,
            seed.Inputs,
            named,
            seed.CommandTypes(),
            commandLogCopy: null,
            content: content.Fingerprint))
        {
            before = seed.RecordUpToTheBrokenTick(broken.Bot, failure.Tick, replay);
            replay.Flush();
        }

        replayFile.Position = 0;
        return TheCheckpointsOf(replayFile);
    }

    // The trail as the bundle records it, read back off the replay that was just written rather than kept
    // while it was: a seed that broke after a million ticks recorded a million checkpoints, and the reader
    // of the replay is the one place that holds them.
    private static ReplayCheckpoint[] TheCheckpointsOf(FileStream replayFile)
    {
        var replay = Replay.ReadFrom(replayFile, new ReplayReadLimits());
        var trail = new ReplayCheckpoint[replay.Checkpoints.Count];
        for (var order = 0; order < trail.Length; order++)
        {
            trail[order] = replay.Checkpoints[order];
        }

        replayFile.Position = 0;
        return trail;
    }

    // The seed and the bot, as a report names them, which is what stands in for a run's own folder name.
    private static string Named(PlayedSeed broken) =>
        FormattableString.Invariant($"soak-seed-{broken.Seed}-{broken.Bot}");
}
