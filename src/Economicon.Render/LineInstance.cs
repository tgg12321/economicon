// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>
/// One segment of a line as the GPU reads it: the record the line shader takes per instance, 40 bytes of the
/// segment's two ends, the clip it is cut to, half the line's width and the colour, all in world units. The
/// shader turns it into the four corners of a quad, the same way a sprite's record becomes one
/// (<see cref="SpriteInstance"/>).
/// </summary>
/// <remarks>
/// The clip travels with the segment rather than being set as a scissor, because a scissor belongs to the
/// render pass and would end a batch wherever the clip changed. A line is not an axis-aligned rectangle, so
/// the cut cannot be done on the CPU as a sprite's is (<see cref="SpriteInstance.CutTo"/>): the fragment
/// shader drops the pixels outside it (progress.md, T3).
/// </remarks>
[StructLayout(LayoutKind.Sequential, Size = Bytes)]
internal struct LineInstance
{
    /// <summary>The stride the pipeline reads these records at.</summary>
    internal const int Bytes = 40;

    internal const uint ClipOffset = 4 * sizeof(float);
    internal const uint HalfWidthOffset = 8 * sizeof(float);
    internal const uint TintOffset = 9 * sizeof(float);

    private float _fromX;
    private float _fromY;
    private float _toX;
    private float _toY;
    private float _clipLeft;
    private float _clipTop;
    private float _clipRight;
    private float _clipBottom;
    private float _halfWidth;
    private byte _red;
    private byte _green;
    private byte _blue;
    private byte _alpha;

    /// <summary>What every segment of a line of that half-width shares, cut to those clip edges.</summary>
    internal static LineInstance Of(
        float halfWidth,
        float clipLeft,
        float clipTop,
        float clipRight,
        float clipBottom,
        Rgba tint) => new()
        {
            _clipLeft = clipLeft,
            _clipTop = clipTop,
            _clipRight = clipRight,
            _clipBottom = clipBottom,
            _halfWidth = halfWidth,
            _red = tint.Red,
            _green = tint.Green,
            _blue = tint.Blue,
            _alpha = tint.Alpha,
        };

    /// <summary>This line's record for its segment between two points.</summary>
    internal readonly LineInstance Between(Vector2 from, Vector2 to) => this with
    {
        _fromX = from.X,
        _fromY = from.Y,
        _toX = to.X,
        _toY = to.Y,
    };
}
