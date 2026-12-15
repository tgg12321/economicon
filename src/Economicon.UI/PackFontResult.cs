// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;

namespace Economicon.UI;

/// <summary>
/// What registering a font from the packs loaded gave: the number its glyphs are asked for by, or the one
/// fault that stopped it.
/// </summary>
/// <param name="Font">
/// The font's number, or <see cref="NoFont"/> when a fault stopped the registration.
/// </param>
/// <param name="Error">The fault that stopped it, or <see langword="null"/> when there was none.</param>
public readonly record struct PackFontResult(int Font, ContentError? Error)
{
    /// <summary>
    /// The number a faulted registration answers with, which no font is registered under: a caller that
    /// draws with it without reading <see cref="Ok"/> is told so rather than drawing the first font instead.
    /// </summary>
    public const int NoFont = -1;

    /// <summary>Whether the font was registered.</summary>
    public bool Ok => Error is null;
}
