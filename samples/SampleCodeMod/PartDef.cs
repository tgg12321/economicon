// SPDX-License-Identifier: AGPL-3.0-only

namespace SampleCodeMod;

/// <summary>
/// The kind of content this mod brings: one part of what it tallies, which says where that part's tally
/// starts and what every tick adds to it. A def type is an immutable record, and a field a def file must
/// write is <c>required</c>. The numbers mean nothing on their own - this mod's content is synthetic - but
/// they are the mod's own, so a store holding them is a store built from this pack's defs.
/// </summary>
public sealed record PartDef
{
    /// <summary>What this part's tally holds when the world is built.</summary>
    public required long Start { get; init; }

    /// <summary>What one tick adds to it.</summary>
    public required long Step { get; init; }
}
