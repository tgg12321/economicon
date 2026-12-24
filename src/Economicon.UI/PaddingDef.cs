// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The space a style keeps between a widget's edges and its content, in logical pixels. Written whole
/// because an inset is one value: a style that sets padding at all sets all four sides.
/// </summary>
public sealed record PaddingDef
{
    /// <summary>The space inside the left edge.</summary>
    public required long Left { get; init; }

    /// <summary>The space inside the top edge.</summary>
    public required long Top { get; init; }

    /// <summary>The space inside the right edge.</summary>
    public required long Right { get; init; }

    /// <summary>The space inside the bottom edge.</summary>
    public required long Bottom { get; init; }
}
