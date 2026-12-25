// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>
/// One sprite as the GPU reads it: the record the sprite shader takes per instance, 40 bytes of position and
/// size in world units, the sub-rectangle as texture coordinates, and the tint. T1 measured this
/// layout against a storage buffer and against four expanded corners per sprite and chose it.
/// </summary>
[StructLayout(LayoutKind.Sequential, Size = Bytes)]
internal struct SpriteInstance
{
    /// <summary>The stride the pipeline reads these records at: four bytes of padding keep it a multiple of 8.</summary>
    internal const int Bytes = 40;

    internal const uint TexCoordRectangleOffset = 4 * sizeof(float);
    internal const uint TintOffset = 8 * sizeof(float);

    private float _left;
    private float _top;
    private float _width;
    private float _height;
    private float _texCoordLeft;
    private float _texCoordTop;
    private float _texCoordRight;
    private float _texCoordBottom;
    private byte _red;
    private byte _green;
    private byte _blue;
    private byte _alpha;

    /// <summary>
    /// Becomes the record for one sprite of a texture, whose size turns its texels into texture coordinates.
    /// Written where it is kept rather than built and copied there: over the 22,000 sprites of widgets-load that
    /// takes 0.52 ms of queueing against 0.54 (work/m5-widgets/progress.md, 2026-12-25).
    /// </summary>
    internal void Take(in Sprite sprite, Texture texture)
    {
        _left = sprite.Position.X;
        _top = sprite.Position.Y;
        _width = sprite.Size.X;
        _height = sprite.Size.Y;
        _texCoordLeft = sprite.Source.Left * texture.TexelsAcross;
        _texCoordTop = sprite.Source.Top * texture.TexelsDown;
        _texCoordRight = (sprite.Source.Left + sprite.Source.Width) * texture.TexelsAcross;
        _texCoordBottom = (sprite.Source.Top + sprite.Source.Height) * texture.TexelsDown;
        _red = sprite.Tint.Red;
        _green = sprite.Tint.Green;
        _blue = sprite.Tint.Blue;
        _alpha = sprite.Tint.Alpha;
    }

    /// <summary>
    /// The record for one sprite cut to a clip's edges, which the caller has judged to cross it: the part
    /// inside the clip, carrying the texture coordinates of the texels under that part. A sprite is an
    /// axis-aligned rectangle, so the cut is exact and leaves the sprite in the batch it was already in
    /// (progress.md, T7).
    /// </summary>
    internal static SpriteInstance CutTo(
        in Sprite sprite, Texture texture, float clipLeft, float clipTop, float clipRight, float clipBottom)
    {
        var left = sprite.Position.X;
        var top = sprite.Position.Y;
        var right = left + sprite.Size.X;
        var bottom = top + sprite.Size.Y;
        var cutLeft = MathF.Max(left, clipLeft);
        var cutTop = MathF.Max(top, clipTop);
        var cutRight = MathF.Min(right, clipRight);
        var cutBottom = MathF.Min(bottom, clipBottom);

        var texCoordLeft = sprite.Source.Left * texture.TexelsAcross;
        var texCoordTop = sprite.Source.Top * texture.TexelsDown;
        var texCoordRight = (sprite.Source.Left + sprite.Source.Width) * texture.TexelsAcross;
        var texCoordBottom = (sprite.Source.Top + sprite.Source.Height) * texture.TexelsDown;
        var acrossPerUnit = (texCoordRight - texCoordLeft) / (right - left);
        var downPerUnit = (texCoordBottom - texCoordTop) / (bottom - top);

        return new SpriteInstance
        {
            _left = cutLeft,
            _top = cutTop,
            _width = cutRight - cutLeft,
            _height = cutBottom - cutTop,
            _texCoordLeft = texCoordLeft + ((cutLeft - left) * acrossPerUnit),
            _texCoordTop = texCoordTop + ((cutTop - top) * downPerUnit),
            _texCoordRight = texCoordRight - ((right - cutRight) * acrossPerUnit),
            _texCoordBottom = texCoordBottom - ((bottom - cutBottom) * downPerUnit),
            _red = sprite.Tint.Red,
            _green = sprite.Tint.Green,
            _blue = sprite.Tint.Blue,
            _alpha = sprite.Tint.Alpha,
        };
    }
}
