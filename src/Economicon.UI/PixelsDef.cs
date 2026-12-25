// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One size a style sets, in logical pixels. A record of its own so the field holding it can be left out:
/// a def file has no optional number, only an optional record, and a size a style does not set has to read
/// as unset so the theme it is built on still decides it (progress.md, T1).
/// </summary>
public sealed record PixelsDef
{
    /// <summary>The size in logical pixels, which the scale of the window multiplies.</summary>
    public required long Pixels { get; init; }
}
