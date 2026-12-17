// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Persistence.Tests;

/// <summary>
/// The numbers a replay records a world's inputs as, in the order its head holds them after the seed: which
/// one a test writes over to make a damaged file.
/// </summary>
public enum WorldInput
{
    ChunkSize,
    MaximumLiveEntityIds,
    StartingEntityRows,
    StartingEntityCommands,
    CheckpointInterval,
    CommandCapacity,
    CommandPayloadByteCapacity,
    CommandPayloadByteLimit,
    EventCapacity,
    DefCount,
}
