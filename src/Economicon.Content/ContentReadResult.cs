// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Content;

/// <summary>
/// What reading one file gave: the file, or the one fault that stopped it. A broken pack is ordinary input,
/// not an exceptional condition, so nothing is thrown for it.
/// </summary>
/// <param name="File">The file that was read, or <see langword="null"/> when a fault stopped it.</param>
/// <param name="Error">The fault that stopped the read, or <see langword="null"/> when there was none.</param>
public readonly record struct ContentReadResult(ContentFile? File, ContentError? Error)
{
    /// <summary>Whether the file was read.</summary>
    public bool Ok => Error is null;
}
