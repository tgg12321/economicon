// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The committed pictures: three PNG files an image viewer opens, each re-rendered here and compared with the
/// file through <see cref="PngGolden"/>. They are what a person checks the colour mapping against by eye, and
/// what would change visibly if the ramp or the encoder ever did.
/// </summary>
public class FieldImageGoldenTests
{
    [Test]
    public void Orientation_ReRendered_IsTheCommittedPicture()
    {
        var image = new FieldRasterizer().Render(width: 3, height: 2, FieldGrids.Orientation);

        PngGolden.Check("orientation", 3, 2, image.Pixels);
    }

    [Test]
    public void Bowl_ReRendered_IsTheCommittedPicture()
    {
        var image = new FieldRasterizer().Render(width: 97, height: 61, FieldGrids.Bowl(97, 61));

        PngGolden.Check("bowl", 97, 61, image.Pixels);
    }

    [Test]
    public void Fixed64Diagonal_ReRendered_IsTheCommittedPicture()
    {
        var raws = FieldGrids.Diagonal(64, 48);
        var image = new FieldRasterizer().Render(width: 64, height: 48, Array.ConvertAll(raws, Fixed64.FromRaw));

        PngGolden.Check("fixed64-diagonal", 64, 48, image.Pixels);
    }
}
