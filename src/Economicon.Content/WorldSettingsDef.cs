// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// The engine's own numbers for a world, as a def of the game's base pack: how wide a chunk of parallel work
/// is, how often a store is hashed, and how large the rings a world keeps commands, payload bytes and events
/// in are. Read once when a world is built (design section 4.6), so a mod that patches this def tunes the
/// engine itself without the host knowing anything about it.
/// </summary>
/// <remarks>
/// Every number is a <c>long</c>, the whole number a def file holds; a world's settings are 32-bit counts of
/// rows, bytes and ticks, so one past that range is refused when the content reaches the builder rather than
/// wrapping into a size the world would then run on. Every field is <c>required</c>: a world runs on one
/// def, so a file that leaves a number out would leave the world reading it from somewhere else, and there
/// would be two sources for one value. Settings that say
/// only how much of itself a world keeps for its host to read back - how many ticks of timings and of hashes
/// it holds - are not here: they are the host's, not the content's, because the host is what drains them.
/// </remarks>
public sealed record WorldSettingsDef
{
    /// <summary>How many rows of a store one unit of parallel work covers.</summary>
    public required long ChunkSize { get; init; }

    /// <summary>How many ticks apart a store is hashed, where a world does not hash every store every tick.</summary>
    public required long StoreHashInterval { get; init; }

    /// <summary>How many commands a world's queue holds in one tick.</summary>
    public required long CommandCapacity { get; init; }

    /// <summary>How many payload bytes that queue holds in one tick, over all of its commands.</summary>
    public required long CommandPayloadByteCapacity { get; init; }

    /// <summary>The largest payload one command may carry, in bytes.</summary>
    public required long CommandPayloadByteLimit { get; init; }

    /// <summary>How many events of one type a world holds in one tick.</summary>
    public required long EventCapacity { get; init; }
}
