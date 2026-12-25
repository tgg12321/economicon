// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Host;
using Economicon.Render;
using Economicon.UI;
using SampleScreen.Presentation;

namespace SampleScreen.Run;

/// <summary>
/// The one frame of interface a game's own executable writes: the pass is given a camera over the target's
/// pixels, the screen is laid out and written to a draw list, and that list is drawn. Everything the renderer
/// is asked for is here and nothing of it is in the sample's own interface code (goal.md, <i>Only engine UI</i>),
/// which is why the view writes a list and this draws it.
/// </summary>
/// <param name="view">The screen laid out and written to the list each frame.</param>
/// <param name="list">What the frame draws, written since its own start of frame.</param>
/// <param name="glyphs">The atlas and rasterizer the text's glyphs come from.</param>
/// <param name="font">The number the screen's font was registered under.</param>
internal sealed class DrawnScreen(ScreenView view, UiDrawList list, GlyphSupply glyphs, int font) : IDisposable
{
    private TextDrawer? _text;
    private UiDrawer? _drawer;

    /// <summary>Draws one frame of the screen. Called by the thread that draws, once a frame.</summary>
    public void Draw(ViewFrame frame, ViewLease<PublishedLine> lease)
    {
        // Built on the first frame, because both need the renderer the frame carries and nothing before the
        // first frame has one.
        _text ??= new TextDrawer(frame.Renderer, glyphs);
        _drawer ??= new UiDrawer(frame.Renderer, _text);
        var (width, height) = frame.SizeInPixels;
        frame.Renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(width, height));
        _text.StartFrame();
        view.Frame(lease, width, height, list);
        _drawer.Draw(list, UiScale.One, font);
    }

    /// <summary>Releases the atlas pages, which are textures of the host's renderer.</summary>
    public void Dispose() => _text?.Dispose();
}
