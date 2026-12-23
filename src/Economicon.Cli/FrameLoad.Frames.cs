// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;

namespace Economicon.Cli;

/// <summary>
/// What one frame of the combined scene does once the setup is over, and what the pass reads off it: the
/// host's own frame, the glyph thread woken, and the tick, the inventory and the resource work the frame
/// held (work/m4-frame-bench/goal.md, <c>frame-load</c>). Nothing here allocates.
/// </summary>
internal sealed partial class FrameLoad
{
    // What one measured frame does: pump, draw both views, and observe what the frame held. Nothing here
    // allocates.
    private void Frame()
    {
        _frames++;
        _render = _host.NextFrame(Background);
        _work!.Wake();
        if (_frames <= this.WarmupFrames)
        {
            ObserveTheTickThisFrameShowed(measured: false);
            return;
        }

        // Published as the frame counts it: the thread the resource work is asked on reads it to know that
        // the pass has begun measuring (FrameLoad.Resources).
        Volatile.Write(ref _measuredFrames, _measuredFrames + 1);
        if (_render.CompletedFrame == _render.SubmittedFrame)
        {
            // The queue was drained when the frame ended, so this frame waited on the GPU for its own
            // submission instead of leaving it in flight (the host rows check the same thing).
            _frameWaits++;
        }

        ObserveTheTickThisFrameShowed(measured: true);
        ObserveWhatThisFrameDrew();
        ObserveTheResourceWorkThisFrameSaw();
    }

    private void ObserveTheTickThisFrameShowed(bool measured)
    {
        if (_host.Report.PublicationTick is not { } shown)
        {
            if (measured)
            {
                _framesWithNoPublicationTick++;
            }

            return;
        }

        if (_firstShownTick < 0 || (measured && _measuredFrames == 1))
        {
            _firstShownTick = shown;
        }

        _lastShownTick = shown;
    }

    // Every measured frame holds the whole composition or the pass says so: the sprites of the field, the
    // sample's figures and the mesh's horizon line in the scene pass, the brackets over them, every glyph of
    // the readouts and the tick's own digits in the interface pass, and one mesh instance a tile with the
    // ground under each figure. A frame short of any of them drew less than the scene it reports.
    private void ObserveWhatThisFrameDrew()
    {
        var scene = _render.Passes[(int)RenderPass.Scene];
        var overlays = _render.Passes[(int)RenderPass.Overlays].SpritesDrawn;
        var ui = _render.Passes[(int)RenderPass.Ui].SpritesDrawn;
        var text = _text!.Report;
        var glyphs = text.GlyphsDrawn;

        // The art sprites this frame held: every texture the field asked the frame for was either drawn or
        // skipped for want of its pixels, so what is left of the scene pass is the composition's own however
        // much of the load had arrived.
        var artAsked = _art.AskedWhenItLastDrew;
        var artDrawn = artAsked - _render.SpritesSkipped;
        var newMeshes = _meshUpload!.Drawn;

        // The refill empties the atlas while the frames draw, so the frames until its glyphs are back draw
        // fewer of them. Those frames are counted as their own number and are not frames short of the scene:
        // what the refill may not do is cost a frame its budget (goal.md).
        var glyphsComingBack = text.Atlas.Pending > 0 || text.PagesWaitingForTheGpu > 0;

        _leastScenePassSprites = Math.Min(_leastScenePassSprites, scene.SpritesDrawn - artDrawn);
        _leastOverlayPassSprites = Math.Min(_leastOverlayPassSprites, overlays);
        _leastArtDrawn = Math.Min(_leastArtDrawn, artDrawn);
        if (glyphsComingBack)
        {
            // The glyphs of a frame drawn while the refilled atlas is filling again are the refill's number
            // and not the screen's, so they are kept as the refill's own (FrameLoad.Resources).
            _leastGlyphsWhileTheAtlasRefilled = Math.Min(_leastGlyphsWhileTheAtlasRefilled, glyphs);
        }
        else
        {
            _leastUiPassSprites = Math.Min(_leastUiPassSprites, ui);
            _leastGlyphsDrawn = Math.Min(_leastGlyphsDrawn, glyphs);
        }

        _mostSpritesSkipped = Math.Max(_mostSpritesSkipped, _render.SpritesSkipped);
        _mostMeshInstancesSkipped = Math.Max(_mostMeshInstancesSkipped, _render.MeshInstancesSkipped);
        if (scene.SpritesDrawn - artDrawn != this.ScenePassSprites
            || overlays != MeshField.SpritesAFrame - MeshField.SpritesInTheScenePass
            || scene.MeshInstancesDrawn != this.MeshInstances + newMeshes
            || _render.SpritesSkipped > artAsked
            || _render.MeshInstancesSkipped > 0
            || (!glyphsComingBack && (ui < TextScreen.Glyphs || glyphs != TextScreen.Glyphs)))
        {
            _framesShortOfTheWholeScene++;
        }
    }

    // Read straight after the frame the pass has just drawn, while the host's and the renderer's reports still
    // hold it: the pass keeps this until the GPU reports the frame finished (FrameEvidence).
    private FrameEvidence Evidence() => new(
        _render.SubmittedFrame,
        _host.Report.PublicationTick,
        _render.CpuTimeToSubmit,
        CpuFrameTime: default,
        _render.DrawCalls,
        _render.SpritesDrawn,
        _render.MeshInstancesDrawn);

    // The pass ends with frames still in flight; draining them lets the last of them be measured too.
    private void Drain() => _host.WaitForFrame();
}
