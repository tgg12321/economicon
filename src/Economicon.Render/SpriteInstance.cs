// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>
/// One sprite as the GPU reads it: the record the sprite shader takes per instance, 40 bytes of position and
/// size in the target's pixels, the sub-rectangle as texture coordinates, and the tint. T1 measured this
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

    /// <summary>The record for one sprite of a texture, whose size turns its texels into texture coordinates.</summary>
    internal static SpriteInstance Of(in Sprite sprite, Texture texture) => new()
    {
        _left = sprite.Position.X,
        _top = sprite.Position.Y,
        _width = sprite.Size.X,
        _height = sprite.Size.Y,
        _texCoordLeft = (float)sprite.Source.Left / texture.Width,
        _texCoordTop = (float)sprite.Source.Top / texture.Height,
        _texCoordRight = (float)(sprite.Source.Left + sprite.Source.Width) / texture.Width,
        _texCoordBottom = (float)(sprite.Source.Top + sprite.Source.Height) / texture.Height,
        _red = sprite.Tint.Red,
        _green = sprite.Tint.Green,
        _blue = sprite.Tint.Blue,
        _alpha = sprite.Tint.Alpha,
    };
}
