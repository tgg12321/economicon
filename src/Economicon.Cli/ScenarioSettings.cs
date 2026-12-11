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
    int CheckpointInterval, int HitchBudgetMicroseconds, int HitchLimit, int PageSize, int MaximumEntities,
    int? WorkerThreads)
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
    /// The most entities the world may hold at once, which is what its entity IDs and its archetype tables
    /// are sized by. 1 is the fewest an allocator is built with: a scenario whose modules spawn says how
    /// many it needs, and a scenario whose modules do not pays for none (progress.md, T8).
    /// </summary>
    public const int DefaultMaximumEntities = 1;

    public static ScenarioSettings Default => new(
        DefaultCheckpointInterval, DefaultHitchBudgetMicroseconds, DefaultHitchLimit, DefaultPageSize,
        DefaultMaximumEntities, DefaultWorkerThreads);

    /// <summary>
    /// What a file that says nothing about worker threads leaves standing: nothing, so the host's own
    /// default decides (<see cref="JobThreads"/>). How many threads are worth using is a fact about the
    /// machine and the engine reads none; a thread count may not reach a result, so a file may say nothing.
    /// </summary>
    public static int? DefaultWorkerThreads => null;
}
