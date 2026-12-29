// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;

namespace Mercator.Render;

// What the renderer draws as sprites: a filled rectangle, a run of line segments, one sprite and a run of
// them, with the checks every one of them passes first. Meshes are drawn by Renderer.Meshes.
public sealed unsafe partial class Renderer
{
    /// <inheritdoc/>
    public void DrawRectangle(RenderPass pass, Vector2 position, Vector2 size, Rgba tint, int sortKey = 0) =>
        DrawSprite(
            pass,
            _rectangles,
            new Material(TextureFilter.Nearest),
            new Sprite(position, size, WholeTexel, tint, sortKey));

    /// <inheritdoc/>
    public void DrawLine(RenderPass pass, ReadOnlySpan<Vector2> points, float width, Rgba tint, int sortKey = 0)
    {
        ThrowIfNoFrameIsRunning();
        ThrowIfThePassDrawsNothing(pass);
        CheckTheLine(points, width);
        if (!_cameras.Has(pass))
        {
            throw new InvalidOperationException(
                $"The {pass} pass was given no camera this frame: a pass is given its camera before the first line drawn into it.");
        }

        _sprites.AddLine(pass, points, width, tint, sortKey);
    }

    /// <inheritdoc/>
    public void DrawSprite(RenderPass pass, Texture texture, Material material, in Sprite sprite)
    {
        ThrowIfTheDrawingIsRefused(pass, texture, material);
        ThrowIfTheSourceIsNotInsideTheTexture(texture, sprite);
        ThrowIfThePassHasNoCamera(pass);

        // A texture whose pixels have not all reached the GPU would draw rows of whatever its memory held,
        // and waiting for them would be the frame waiting for an upload (design section 4.2).
        if (!texture.IsReady)
        {
            _spritesSkipped++;
            return;
        }

        _sprites.Add(pass, texture, material, sprite);
    }

    /// <inheritdoc/>
    public void DrawSprites(RenderPass pass, Texture texture, Material material, ReadOnlySpan<Sprite> sprites)
    {
        ThrowIfTheDrawingIsRefused(pass, texture, material);
        ThrowIfThePassHasNoCamera(pass);
        if (!texture.IsReady)
        {
            _spritesSkipped += sprites.Length;
            return;
        }

        // Everything above holds for the whole run, so a frame of a hundred thousand sprites pays it once;
        // what is left per sprite is the sprite's own part of the texture (progress.md, T16).
        foreach (ref readonly var sprite in sprites)
        {
            ThrowIfTheSourceIsNotInsideTheTexture(texture, sprite);
            _sprites.Add(pass, texture, material, sprite);
        }
    }

    // What has to hold before any sprite of a pass, texture and material is taken, whether one or a run.
    private void ThrowIfTheDrawingIsRefused(RenderPass pass, Texture texture, Material material)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ThrowIfNoFrameIsRunning();
        ThrowIfThePassDrawsNothing(pass);
        if (material.Filter is < TextureFilter.Nearest or > TextureFilter.Linear)
        {
            throw new ArgumentOutOfRangeException(
                nameof(material), material.Filter, "A material's filter is one the engine has a sampler for.");
        }

        texture.ThrowIfDisposed();
    }

    private void ThrowIfThePassHasNoCamera(RenderPass pass)
    {
        if (!_cameras.Has(pass))
        {
            throw new InvalidOperationException(
                $"The {pass} pass was given no camera this frame: a pass is given its camera before the first sprite drawn into it.");
        }
    }

    private static void ThrowIfTheSourceIsNotInsideTheTexture(Texture texture, in Sprite sprite)
    {
        if (!texture.Holds(sprite.Source))
        {
            throw new ArgumentOutOfRangeException(
                nameof(sprite),
                $"A sprite's part of its texture, {sprite.Source.Left}, {sprite.Source.Top}, {sprite.Source.Width} by {sprite.Source.Height} texels, is not inside a texture of {texture.Width} by {texture.Height}.");
        }
    }

    // The whole of the renderer's own texel, which every rectangle is drawn from.
    private static TexelRect WholeTexel => new(0, 0, 1, 1);
}
