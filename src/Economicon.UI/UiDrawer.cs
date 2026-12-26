// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>
/// Draws a frame of interface through <see cref="RenderPass.Ui"/>: every quad of a <see cref="UiDrawList"/>
/// as a filled rectangle, then every line, then every glyph run as text, each under the clip it was written
/// with and at the pixels <see cref="UiScale"/> puts it at (design section 10).
/// </summary>
/// <remarks>
/// <para>
/// The order is the list's own, and the renderer draws sprites of equal sort keys in the order it was given
/// them, so the picture is painter's order: a quad written later covers one written earlier, and text covers
/// every quad. Neighbours in that order that share a texture are one batch, so a screen of quads is one draw
/// call and the text over it one more per atlas page. Each entry carries its own layer
/// (<see cref="UiDrawList.TheScreen"/>, <see cref="UiDrawList.OverTheWholeFrame"/>), which the renderer
/// sorts by first: a note's quad covers the lines under it, however the three layers are walked here.
/// </para>
/// <para>
/// Every quad is drawn in its tint alone and every run from the atlas pages, which is what
/// <see cref="UiDrawList"/> writes; a kind of texture a mod brings would gain its case here. A line carries
/// no texture at all, so it is drawn from its own points and never batched with the quads.
/// </para>
/// </remarks>
public sealed class UiDrawer
{
    private readonly IRenderer _renderer;
    private readonly TextDrawer _text;

    /// <summary>Draws through <paramref name="renderer"/>, with text through <paramref name="text"/>.</summary>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public UiDrawer(IRenderer renderer, TextDrawer text)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(text);

        _renderer = renderer;
        _text = text;
    }

    /// <summary>
    /// Draws everything the list holds, on the frame thread, allocating nothing. The frame is already open,
    /// <see cref="RenderPass.Ui"/> already has its camera over the target's pixels, and
    /// <see cref="TextDrawer.StartFrame"/> has already been called for this frame.
    /// </summary>
    /// <param name="list">What the frame draws, written since its <see cref="UiDrawList.StartFrame"/>.</param>
    /// <param name="scale">The scale the list's logical units are drawn at.</param>
    /// <param name="font">The number the runs' font was registered under.</param>
    /// <exception cref="ArgumentNullException"><paramref name="list"/> is null.</exception>
    /// <exception cref="InvalidOperationException">No frame is running, or the pass has no camera.</exception>
    public void Draw(UiDrawList list, UiScale scale, int font)
    {
        ArgumentNullException.ThrowIfNull(list);

        // Nothing has been clipped this frame, so the first entry of any layer hands the renderer its clip.
        var clip = -1;

        DrawQuads(list, scale, ref clip);
        DrawLines(list, scale, ref clip);
        DrawGlyphRuns(list, scale, font, ref clip);
    }

    private void DrawQuads(UiDrawList list, UiScale scale, ref int clip)
    {
        var clips = list.Clips;
        foreach (var quad in list.Quads)
        {
            if (quad.Clip != clip)
            {
                clip = quad.Clip;
                ClipTo(clips[clip], scale);
            }

            var rectangle = scale.PixelsOf(quad.Rectangle);
            _renderer.DrawRectangle(
                RenderPass.Ui,
                new Vector2(rectangle.X, rectangle.Y),
                new Vector2(rectangle.Width, rectangle.Height),
                quad.Tint,
                quad.SortKey);
        }
    }

    private void DrawLines(UiDrawList list, UiScale scale, ref int clip)
    {
        var clips = list.Clips;
        var points = list.LinePoints;
        foreach (var line in list.Polylines)
        {
            if (line.Clip != clip)
            {
                clip = line.Clip;
                ClipTo(clips[clip], scale);
            }

            // A line's points and width are already in pixels: whatever wrote it chose the pixel each point
            // falls on, which for a chart series is the pixel column it was reduced to.
            _renderer.DrawLine(
                RenderPass.Ui,
                points.Slice(line.FirstPoint, line.PointCount),
                line.Width,
                line.Tint,
                line.SortKey);
        }
    }

    private void DrawGlyphRuns(UiDrawList list, UiScale scale, int font, ref int clip)
    {
        var clips = list.Clips;
        var glyphs = list.Glyphs;
        foreach (var run in list.GlyphRuns)
        {
            if (run.Clip != clip)
            {
                clip = run.Clip;
                ClipTo(clips[clip], scale);
            }

            // A run's own position is in logical units; where each glyph sits inside it is already in pixels,
            // because the text was laid out at the pixel size it is drawn at.
            _text.Draw(
                RenderPass.Ui,
                glyphs.Slice(run.FirstGlyph, run.GlyphCount),
                font,
                run.PixelSize,
                new Vector2(scale.PixelsOf(run.X), scale.PixelsOf(run.Y)),
                run.Tint,
                run.SortKey);
        }
    }

    private void ClipTo(LaidOutRect clip, UiScale scale)
    {
        var pixels = scale.PixelsOf(clip);
        _renderer.ClipTo(
            RenderPass.Ui,
            new ClipRect(
                new Vector2(pixels.X, pixels.Y), new Vector2(pixels.Width, pixels.Height)));
    }
}
