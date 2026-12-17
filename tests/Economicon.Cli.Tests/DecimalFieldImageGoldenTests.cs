// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Tests;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The committed picture of a grid of decimal numbers: a bowl whose cells are fractions, with a block of
/// cells that are no number and a block of endless ones in its two top corners. It is re-drawn here and
/// compared with the file through <see cref="PngGolden"/>, which keeps it beside the whole-number and
/// <see cref="Fixed64"/> pictures (Economicon.Core.Tests, FieldImageGoldenTests): all of them are what a
/// person opens in an image viewer to check a colour scale by eye, and this is the one that would change
/// visibly if the scale over decimal values ever did.
/// </summary>
internal sealed class DecimalFieldImageGoldenTests
{
    // The size of the whole-number bowl, so the two pictures can be looked at side by side.
    private const int Width = 97;
    private const int Height = 61;

    // The corner blocks: wide enough to see at a glance that off-scale cells are not on the ramp at all.
    private const int CornerCells = 5;

    private const int Warmths = 0;

    [Test]
    public void DecimalBowl_ReDrawn_IsTheCommittedPicture()
    {
        var store = new TableStore(
            new NamespacedId("test:warmths"), Width * Height, new GridShape(Width, Height), typeof(double));
        TheBowlIn(store.Write<double>(Warmths));

        var image = DecimalFieldImage.Of(
            new FieldRasterizer(), store, Warmths, new GridShape(Width, Height));

        PngGolden.Check("decimal-bowl", Width, Height, image.Pixels);
    }

    // A bowl of fractions: the squared distance from the middle of the grid, in hundredths, so no cell of it
    // is a whole number and the scale has to come from the values themselves. The top-left corner is no
    // number and the top-right endless, the two kinds a scale has no place for.
    private static void TheBowlIn(Span<double> warmths)
    {
        for (var row = 0; row < Height; row++)
        {
            for (var column = 0; column < Width; column++)
            {
                var acrossFromTheMiddle = column - ((Width - 1) / 2.0);
                var downFromTheMiddle = row - ((Height - 1) / 2.0);
                warmths[(row * Width) + column] =
                    ((acrossFromTheMiddle * acrossFromTheMiddle) + (downFromTheMiddle * downFromTheMiddle)) / 100.0;
            }
        }

        for (var row = 0; row < CornerCells; row++)
        {
            for (var column = 0; column < CornerCells; column++)
            {
                warmths[(row * Width) + column] = double.NaN;
                warmths[(row * Width) + Width - 1 - column] = double.PositiveInfinity;
            }
        }
    }
}
