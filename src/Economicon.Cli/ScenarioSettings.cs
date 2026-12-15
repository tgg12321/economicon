// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Cli;

/// <summary>
/// The numbers of a run a game or a mod would tune, as the scenario file gives them, with the engine's
/// default where the file is silent. They are settings and not constants in the runner so that M3 can move
/// them into content without changing how a run is described.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct ScenarioSettings(
    int CheckpointInterval, int? CheckInterval, int BundleLogLines, int HitchBudgetMicroseconds,
    int HitchLimit, int PageSize, int MaximumEntities, int? WorkerThreads)
{
    /// <summary>How many ticks apart the world's hash goes into the hash trail.</summary>
    public const int DefaultCheckpointInterval = 100;

    /// <summary>
    /// A tick over this is a hitch and is captured with its zones. 13.9 ms is design section 9's hitch line:
    /// twice a 144 fps frame, less the frame's own share.
    /// </summary>
    public const int DefaultHitchBudgetMicroseconds = 13_900;

    /// <summary>How many hitches a report holds in full; past it they are only counted (sized in T5).</summary>
    public const int DefaultHitchLimit = 64;

    /// <summary>How many entries of a list a verb prints before it says how many there are in all.</summary>
    public const int DefaultPageSize = 20;

    /// <summary>
    /// How many of the run's last log lines a failure bundle keeps. 100 is enough for the ticks around a
    /// failure and small enough that a bundle stays a file a reader opens (goal.md, Agents decide).
    /// </summary>
    public const int DefaultBundleLogLines = 100;

    /// <summary>The largest log ring a scenario may allocate for a failure bundle.</summary>
    public const int MaximumBundleLogLines = 10_000;

    /// <summary>
    /// The most entities the world may hold at once, which is what its entity IDs and its archetype tables
    /// are sized by. 1 is the fewest an allocator is built with: a scenario whose modules spawn says how
    /// many it needs, and a scenario whose modules do not pays for none (progress.md, T8).
    /// </summary>
    public const int DefaultMaximumEntities = 1;

    public static ScenarioSettings Default => new(
        DefaultCheckpointInterval, DefaultCheckInterval, DefaultBundleLogLines, DefaultHitchBudgetMicroseconds,
        DefaultHitchLimit, DefaultPageSize, DefaultMaximumEntities, DefaultWorkerThreads);

    /// <summary>
    /// What a file that says nothing about how often the world's rules are checked leaves standing: nothing,
    /// so the engine's own switch decides (<see cref="Economicon.Sim.WorldBuilder.CheckInterval"/>) - every
    /// tick in a run that checks what its systems touch, and never in one that does not. A scenario that
    /// wants its rules checked in a measured run, or not checked in a run that otherwise would, says so.
    /// </summary>
    public static int? DefaultCheckInterval => null;

    /// <summary>
    /// What a file that says nothing about worker threads leaves standing: nothing, so the host's own
    /// default decides (<see cref="JobThreads"/>). How many threads are worth using is a fact about the
    /// machine and the engine reads none; a thread count may not reach a result, so a file may say nothing.
    /// </summary>
    public static int? DefaultWorkerThreads => null;
}
