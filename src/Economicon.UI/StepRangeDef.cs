// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.UI;

/// <summary>
/// The fixed-point steps a number field written in a layout file accepts, from the lowest to the highest: a
/// price, a rate or a ratio. The other half of <see cref="WholeRangeDef"/>.
/// </summary>
public sealed record StepRangeDef
{
    /// <summary>The lowest step the field accepts.</summary>
    public required Fixed64 Lowest { get; init; }

    /// <summary>The highest step the field accepts, which is not under the lowest.</summary>
    public required Fixed64 Highest { get; init; }
}
