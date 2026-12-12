// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>
/// How pictures reach the renderer's GPU: a texture made from pixels, and rows written to one that is
/// already there. Both are carried in on the upload thread over the frames that follow, so neither holds up
/// a frame.
/// </summary>
public sealed unsafe partial class Renderer
{
    /// <inheritdoc/>
    public Texture CreateTexture(int width, int height, ReadOnlyMemory<byte> pixels)
    {
        ThrowIfOverTheLimit("texture", width, height);
        var byteCount = checked(width * height * OffscreenTarget.BytesPerPixel);
        if (pixels.Length != byteCount)
        {
            throw new ArgumentException(
                $"A {width} by {height} texture is made from {byteCount} bytes, not {pixels.Length}.",
                nameof(pixels));
        }

        // The pixels are read on the upload thread alone, so nothing here touches them.
        var texture = new Texture(_app, width, height, pixels);
        _uploads.Add(texture);
        return texture;
    }

    /// <inheritdoc/>
    public void WriteTexture(Texture texture, int firstRow, int rows, ReadOnlyMemory<byte> pixels)
    {
        ArgumentNullException.ThrowIfNull(texture);
        texture.ThrowIfDisposed();
        ArgumentOutOfRangeException.ThrowIfNegative(firstRow);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(firstRow + rows, texture.Height, nameof(rows));
        var byteCount = rows * texture.BytesPerRow;
        if (pixels.Length != byteCount)
        {
            throw new ArgumentException(
                $"{rows} rows of a {texture.Width} by {texture.Height} texture are made from {byteCount} bytes, not {pixels.Length}.",
                nameof(pixels));
        }

        if (!texture.IsReady)
        {
            throw new InvalidOperationException(
                $"The pixels of this {texture.Width} by {texture.Height} texture are still being carried to the GPU: run frames until it is ready before writing rows of it.");
        }

        // The written pixels replace the ones being carried, so a second write would leave the first partly
        // on the GPU and partly not, with no way to tell which rows landed.
        if (texture.IsCarryingAWrite)
        {
            throw new InvalidOperationException(
                $"A write of this {texture.Width} by {texture.Height} texture is still being carried to the GPU: run frames until it has landed before writing to it again.");
        }

        // The pixels are read on the upload thread alone, so nothing here touches them.
        texture.Write(firstRow, rows, pixels);
        _uploads.Add(texture);
    }
}
