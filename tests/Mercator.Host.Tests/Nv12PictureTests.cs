// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Mercator.Host.Tests;

public class Nv12PictureTests
{
    [TestCase(0, 0, 0, 16, 128, 128)]
    [TestCase(255, 255, 255, 235, 128, 128)]
    [TestCase(255, 0, 0, 63, 102, 240)]
    [TestCase(0, 255, 0, 173, 42, 26)]
    [TestCase(0, 0, 255, 32, 240, 118)]
    public void Convert_OfOneColour_GivesItsPublishedBt709Values(int red, int green, int blue, int y, int u, int v)
    {
        var nv12 = Converted(18, 2, _ => ((byte)red, (byte)green, (byte)blue));

        Assert.Multiple(() =>
        {
            Assert.That(nv12[..36], Is.All.EqualTo(y));
            Assert.That(nv12[36..].Where((_, at) => at % 2 == 0), Is.All.EqualTo(u));
            Assert.That(nv12[36..].Where((_, at) => at % 2 == 1), Is.All.EqualTo(v));
        });
    }

    [Test]
    public void Convert_OfAnyPixels_IsTheSameEightAtOnceAsOneByOne()
    {
        var random = new Random(7);
        var pixels = new (byte, byte, byte)[16 * 4];
        for (var at = 0; at < pixels.Length; at++)
        {
            pixels[at] = ((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256));
        }

        var wide = Converted(16, 4, at => pixels[at]);
        var narrow = Enumerable.Range(0, 8)
            .Select(column => Converted(2, 4, at => pixels[(at / 2 * 16) + (column * 2) + (at % 2)]))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(
                wide[..64], Is.EqualTo(Enumerable.Range(0, 64).Select(at => narrow[at % 16 / 2][(at / 16 * 2) + (at % 2)])));
            Assert.That(
                wide[64..],
                Is.EqualTo(Enumerable.Range(0, 32).Select(at => narrow[at % 16 / 2][8 + (at / 16 * 2) + (at % 2)])));
        });
    }

    private static byte[] Converted(int width, int height, Func<int, (byte Red, byte Green, byte Blue)> colour)
    {
        var rgba = new byte[width * height * 4];
        for (var at = 0; at < width * height; at++)
        {
            (rgba[at * 4], rgba[(at * 4) + 1], rgba[(at * 4) + 2]) = colour(at);
        }

        var nv12 = new byte[Nv12Picture.BytesOf(width, height)];
        Nv12Picture.Convert(rgba, width, height, nv12);
        return nv12;
    }
}
