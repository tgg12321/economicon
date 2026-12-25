// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Audio;

/// <summary>Pack fields of a volume bus: a place in the tree every sound plays under.</summary>
/// <remarks>
/// The bus a bus feeds is named <c>feeds</c> and not <c>parent</c>, because <c>parent</c> is the field every
/// def inherits from another by (<c>ReservedFieldNames</c>): a bus def may have both, one saying where its
/// fields come from and one saying where its sound goes.
/// </remarks>
public sealed record BusDef
{
    /// <summary>
    /// The bus this one's sound goes on to, or nothing at all for the root: the one bus of a load that feeds
    /// no other and that every other reaches (work/engine-audio/progress.md, T3).
    /// </summary>
    public string? Feeds { get; init; }

    /// <summary>How loud everything on this bus and under it plays, from zero to one.</summary>
    public required Fixed64 Volume { get; init; }
}
