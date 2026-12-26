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
/// <param name="scale">
/// The display's scale times the player's, which the screen is laid out and drawn at. One scale for the whole
/// run: a game works it out from the window it drew into and the player's settings, which neither change
/// between the frames of a capture.
/// </param>
/// <param name="code">
/// The code the run's packs carry, whose own screens are handed their newest publication at the start of
/// every frame, where the sample's own views are handed theirs. A run with no pack of its own loaded reads
/// one length there and leaves.
/// </param>
internal sealed class DrawnScreen(
    ScreenView view, UiDrawList list, GlyphSupply glyphs, int font, UiScale scale, PacksOwnCode code)
    : IDisposable
{
    // Built on the first frame and read by the thread that carries the glyphs, so both go through Volatile.
    private TextDrawer? _text;
    private UiDrawer? _drawer;
    private bool _failed;

    /// <summary>
    /// What the last frame's text drawing did: the glyphs it handed the renderer, the ones it asked for and
    /// could not draw yet, and the atlas pages still on their way to the GPU. A run that has drawn no frame
    /// has no drawer yet and so has drawn no glyph, which is what the empty report says. Read off the frame
    /// path, after the last frame.
    /// </summary>
    public TextFrameReport Text => Volatile.Read(ref _text)?.Report ?? default;

    /// <summary>
    /// Rasterizes the glyphs the frames have asked for and carries the atlas pages they are on to the GPU,
    /// answering how many it rasterized. Called by a thread of the run's own and never by the one that draws:
    /// rasterizing a glyph and expanding a page into colours are heavy one-off work (design section 4.2).
    /// Nothing to do before the first frame, which is what builds the drawer.
    /// </summary>
    public int SendGlyphsToTheGpu() => Volatile.Read(ref _text)?.SendGlyphsToTheGpu() ?? 0;

    /// <summary>
    /// Says that a frame of this screen failed, so the pages are left where they are when it is disposed.
    /// Called by the thread that draws, between frames.
    /// </summary>
    public void AFrameFailed() => _failed = true;

    /// <summary>Draws one frame of the screen. Called by the thread that draws, once a frame.</summary>
    public void Draw(ViewFrame frame, ViewLease<PublishedLine> lease)
    {
        // Built on the first frame, because both need the renderer the frame carries and nothing before the
        // first frame has one. Published only once it is built, so the thread carrying the glyphs never
        // reaches a half-built drawer.
        var text = _text;
        if (text is null)
        {
            text = new TextDrawer(frame.Renderer, glyphs);
            _drawer = new UiDrawer(frame.Renderer, text);
            Volatile.Write(ref _text, text);
        }

        // Before the screen is laid out: a screen a pack brought shows the numbers of the newest publication
        // that pack's own simulation side handed over, as the sample's own view shows the lease below.
        code.TakeTheNewest();

        var (width, height) = frame.SizeInPixels;
        frame.Renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(width, height));
        text.StartFrame();
        view.Frame(lease, width, height, scale, list);
        _drawer!.Draw(list, scale, font);
    }

    /// <summary>
    /// Releases the atlas pages, which are textures of the host's renderer, and leaves them to the renderer
    /// after a failed frame. A frame that threw submitted nothing it had handed the renderer, so a page of
    /// glyphs is still on its way to the GPU, and a page under pixels in flight may not be released
    /// (Texture.Dispose) by anyone but the renderer, which stops those uploads as it shuts down. Releasing
    /// them here would leave the run reporting a page nobody could release rather than what really failed.
    /// </summary>
    public void Dispose()
    {
        if (_failed)
        {
            return;
        }

        Volatile.Read(ref _text)?.Dispose();
    }
}
