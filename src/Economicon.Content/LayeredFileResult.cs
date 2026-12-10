// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;

namespace Economicon.Content;

/// <summary>
/// What looking one path up across a load order gave: the file of the latest pack holding it and the packs
/// that file overrides, or the one fault that stopped the lookup. A path no pack holds is an ordinary answer
/// with a fault, not an exception, because a game asking for a file a mod may or may not carry is not an
/// exceptional condition.
/// </summary>
/// <param name="File">
/// The file of the latest pack in load order holding the path, or <see langword="null"/> when a fault
/// stopped the lookup.
/// </param>
/// <param name="Overrides">
/// The IDs of the packs that also hold the path, earliest in load order first, so a game can show a player
/// what a mod replaced. Empty when the file overrides nothing.
/// </param>
/// <param name="Error">The fault that stopped the lookup, or <see langword="null"/> when there was none.</param>
public readonly record struct LayeredFileResult(
    PackFile? File,
    ImmutableArray<string> Overrides,
    ContentError? Error)
{
    /// <summary>Whether a pack holds the path.</summary>
    public bool Ok => Error is null;
}
