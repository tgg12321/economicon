// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// What reading a pack's manifest gave: the manifest, or the one fault that stopped it. A manifest a player
/// shares is ordinary input, not an exceptional condition, so nothing is thrown for a broken one.
/// </summary>
/// <param name="Manifest">The manifest, or <see langword="null"/> when a fault stopped it.</param>
/// <param name="Error">The fault that stopped it, or <see langword="null"/> when there was none.</param>
public readonly record struct PackManifestResult(PackManifest? Manifest, ContentError? Error)
{
    /// <summary>Whether the manifest was read.</summary>
    public bool Ok => Error is null;
}
