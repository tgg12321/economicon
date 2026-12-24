// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// The whole numbers a number field written in a layout file accepts, from the lowest to the highest. The
/// record a file writes is what says which of the engine's two exact numbers the field is read as, so nothing
/// in a layout file spells a number kind out and no file can name one the engine has not got
/// (<see cref="StepRangeDef"/> is the other).
/// </summary>
public sealed record WholeRangeDef
{
    /// <summary>The lowest number the field accepts.</summary>
    public required long Lowest { get; init; }

    /// <summary>The highest number the field accepts, which is not under the lowest.</summary>
    public required long Highest { get; init; }
}
