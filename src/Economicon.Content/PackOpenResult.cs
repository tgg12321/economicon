// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// What opening a pack gave: the pack, or the one fault that stopped it. A pack a player shares is ordinary
/// input, not an exceptional condition, so nothing is thrown for a broken one.
/// </summary>
/// <param name="Pack">The pack, or <see langword="null"/> when a fault stopped it.</param>
/// <param name="Error">The fault that stopped it, or <see langword="null"/> when there was none.</param>
public readonly record struct PackOpenResult(ContentPack? Pack, ContentError? Error)
{
    /// <summary>Whether the pack was opened.</summary>
    public bool Ok => Error is null;
}
