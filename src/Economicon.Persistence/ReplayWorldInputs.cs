// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// What a world was built from, as a replay records it: its seed and every setting that can change what the
/// run computes or whether it gets that far. The clock, the log, the metric sampler, the profiler and the job
/// scheduler a host hands a world are not here: a run's results do not depend on them. Neither are the
/// settings that only decide how often a run looks at itself (how many ticks of hashes it keeps, how often
/// each store is hashed between checkpoints, whether store access is checked), which
/// <c>work/m2-replays/progress.md</c> records are proved not to move a checkpoint's hash.
/// </summary>
public sealed record ReplayWorldInputs
{
    /// <summary>The world's random root.</summary>
    public required WorldSeed Seed { get; init; }

    /// <summary>
    /// How many rows of a store a parallel system takes at a time: a chunk's random stream is keyed by the
    /// chunk's index, so the same world run with another chunk size is another run.
    /// </summary>
    public required int ChunkSize { get; init; }

    /// <summary>How many entity IDs the world may hold alive at once.</summary>
    public required int MaximumLiveEntityIds { get; init; }

    /// <summary>How many entity rows and entity commands the world's tables start with.</summary>
    public required int StartingEntityRows { get; init; }

    public required int StartingEntityCommands { get; init; }

    /// <summary>Every how many ticks the run recorded a hash of the whole world.</summary>
    public required int CheckpointInterval { get; init; }

    /// <summary>What the world's command queue holds: commands, payload bytes, and bytes in one command.</summary>
    public required int CommandCapacity { get; init; }

    public required int CommandPayloadByteCapacity { get; init; }

    public required int CommandPayloadByteLimit { get; init; }

    /// <summary>How many sim events of one type the world's systems may publish in one tick.</summary>
    public required int EventCapacity { get; init; }

    /// <summary>
    /// How many defs the content the world was built over came to: a world's systems read the defs its
    /// database holds, so a run over other content is another run. The defs themselves are not here - a
    /// replay does not carry a pack - so a playback's host brings the database and this is what it is held
    /// to.
    /// </summary>
    public required int DefCount { get; init; }

    /// <summary>The inputs <paramref name="world"/> builds a world from.</summary>
    public static ReplayWorldInputs Of(WorldBuilder world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return new ReplayWorldInputs
        {
            Seed = world.Seed,
            ChunkSize = world.ChunkSize,
            MaximumLiveEntityIds = world.MaximumLiveEntityIds,
            StartingEntityRows = world.StartingEntityRows,
            StartingEntityCommands = world.StartingEntityCommands,
            CheckpointInterval = world.CheckpointInterval,
            CommandCapacity = world.CommandCapacity,
            CommandPayloadByteCapacity = world.CommandPayloadByteCapacity,
            CommandPayloadByteLimit = world.CommandPayloadByteLimit,
            EventCapacity = world.EventCapacity,
            DefCount = world.Defs.Count,
        };
    }
}
