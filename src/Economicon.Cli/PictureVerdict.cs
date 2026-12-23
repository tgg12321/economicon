// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>What <c>econ compare-pictures</c> found when it held two pictures to its rule.</summary>
internal enum PictureVerdict
{
    /// <summary>Every pixel of both pictures holds the same four bytes.</summary>
    Same,

    /// <summary>The pictures are the same size and at least one pixel of them differs.</summary>
    PixelsDiffer,

    /// <summary>
    /// The pictures are not the same size, so no pixel of one stands against a pixel of the other and the
    /// rule has nothing to measure.
    /// </summary>
    SizesDiffer,
}
