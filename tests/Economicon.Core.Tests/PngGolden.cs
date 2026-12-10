// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// Checks a rendered picture against a committed PNG beside this file, read back through
/// <see cref="PngFile"/>: its header fields and its decoded pixels, never its compressed bytes, which no .NET
/// version promises to repeat. When a golden is missing or differs, the picture that was rendered is written
/// beside it as <c>&lt;name&gt;.received.png</c> (git-ignored) so it can be looked at, and the test fails;
/// nothing is ever recorded silently.
/// </summary>
internal static class PngGolden
{
    private const byte EightBits = 8;

    // PNG colour type 2 is truecolour, three channels and no palette, which is what PngEncoder writes.
    private const byte Truecolour = 2;

    private static readonly string Folder = Path.Combine(Path.GetDirectoryName(ThisFile())!, "goldens");

    /// <summary>
    /// Fails unless <c>goldens/&lt;name&gt;.verified.png</c> decodes to exactly these pixels at exactly this
    /// size.
    /// </summary>
    internal static void Check(string name, int width, int height, ReadOnlySpan<byte> pixels)
    {
        var path = Path.Combine(Folder, name + ".verified.png");
        if (!File.Exists(path))
        {
            Assert.Fail($"There is no golden at {path}. The picture was written to {Received(name, width, height, pixels)}; look at it, and rename it to the golden if it is right.");
        }

        var golden = PngFile.Read(File.ReadAllBytes(path));

        Assert.That(golden.Width, Is.EqualTo(width), "width");
        Assert.That(golden.Height, Is.EqualTo(height), "height");
        Assert.That(golden.BitDepth, Is.EqualTo(EightBits), "bit depth");
        Assert.That(golden.ColourType, Is.EqualTo(Truecolour), "colour type");
        Assert.That(golden.CompressionMethod, Is.EqualTo(0), "compression method");
        Assert.That(golden.FilterMethod, Is.EqualTo(0), "filter method");
        Assert.That(golden.Interlace, Is.EqualTo(0), "interlace");

        if (!pixels.SequenceEqual(golden.Pixels))
        {
            Assert.Fail($"The picture differs from the golden {path}, first at byte {FirstDifference(pixels, golden.Pixels)} of {golden.Pixels.Length}. What was rendered is at {Received(name, width, height, pixels)}.");
        }
    }

    private static int FirstDifference(ReadOnlySpan<byte> rendered, ReadOnlySpan<byte> golden)
    {
        var shared = Math.Min(rendered.Length, golden.Length);
        for (var index = 0; index < shared; index++)
        {
            if (rendered[index] != golden[index])
            {
                return index;
            }
        }

        return shared;
    }

    private static string Received(string name, int width, int height, ReadOnlySpan<byte> pixels)
    {
        var path = Path.Combine(Folder, name + ".received.png");
        Directory.CreateDirectory(Folder);
        using var file = new FileStream(path, FileMode.Create, FileAccess.Write);
        new PngEncoder().Write(file, width, height, pixels);
        return path;
    }

    // The folder the goldens live in is this source file's, so a failure names the path in the checkout the
    // owner would open rather than one under bin.
    private static string ThisFile([CallerFilePath] string path = "") => path;
}
