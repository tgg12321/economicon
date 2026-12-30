// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Render;

namespace Mercator.Cli;

/// <summary>
/// The resource work the combined frame's measured window contains: a hundred pack textures of 1,024 by
/// 1,024 read, decoded and carried to the GPU, sixteen new meshes and a replacement of the field's own
/// geometry, a real font file read and parsed, and the readouts' glyph atlas emptied and filled again - all
/// while the measured frames draw (work/m4-frame-bench/goal.md, "Loading and refill remain inside the
/// measured proof").
/// </summary>
/// <remarks>
/// The files the textures are read from are written before the frame exists, so no measured frame pays for
/// generating them, and the work is asked for from the thread the glyphs are rasterized on and never from a
/// frame: asking for a hundred loads allocates, and the frame thread may not allocate one byte. What each of
/// the four pieces of work then costs is the loading threads' and the GPU's, never the frame's: every
/// measured frame draws what has arrived, counts what has not, and goes on (docs, design section 4.2).
/// </remarks>
internal sealed partial class FrameLoad
{
    /// <summary>
    /// The frames into the measured window that the resource work is asked for at. The first measured frame,
    /// so the loading, the uploads and the refill all fall inside the window however fast the machine draws:
    /// a hundred textures of 4 MiB each take hundreds of frames at the renderer's upload rate, so there is no
    /// machine on which the work lands outside the frames it is measured over.
    /// </summary>
    internal const int ResourceWorkAtMeasuredFrame = 1;

    /// <summary>
    /// The frames a refill may leave the readouts short of their glyphs. The atlas holds the alphabet in both
    /// cases at both sizes and the ten digits - about a hundred and fifty glyphs - and one rasterizing pass
    /// spends 65,536 pixels (<see cref="TextScreen.PixelBudgetPerFrame"/>), so the glyphs come back in a pass
    /// or two and the pages they are on in a frame or two after that. More than this and the refill is not
    /// what the budget says it is, which is a fault and not a shorter scene.
    /// </summary>
    internal const int MostFramesARefillMayCost = 64;

    /// <summary>
    /// The most measured frames a pass goes on for while the textures are still arriving, which is the nightly's
    /// alone: its window is 512 frames, where the scene's own is long past the last of them. The software
    /// driver of the hosted Linux machines makes a texture only between two of its frames, and had 41 of the
    /// hundred after 512 (nightly runs 52375495075 and 52573731950), so all of them take about 1,250; the rest
    /// is room for a slower machine.
    /// </summary>
    internal const int MostFramesTheArtMayTake = 2_048;

    /// <summary>
    /// Whether the window has to go on because a texture asked for is still on its way
    /// (<see cref="BenchmarkScenario.MoreMeasuredTicksNeeded"/>). Reads two numbers and allocates nothing.
    /// </summary>
    internal bool MoreFramesNeeded =>
        _render.SpritesSkipped > 0 && _measuredFrames < MostFramesTheArtMayTake;

    /// <summary>The textures the measured frames load, one sprite of each drawn in every frame.</summary>
    internal int ArtTextures => _art.Textures;

    /// <summary>How many of those textures have reached the GPU.</summary>
    internal int ArtTexturesOnTheGpu => _art.OnTheGpu;

    /// <summary>
    /// How many of those textures have been read and decoded, whether or not the GPU holds them yet: beside
    /// <see cref="ArtTexturesOnTheGpu"/>, it says which half of a load a machine is slow at.
    /// </summary>
    internal int ArtTexturesDecoded => _art.Decoded;

    /// <summary>Measured frames drawn while a texture was still being read, decoded or carried to the GPU.</summary>
    internal int FramesWhileTheArtArrived => _framesWhileTheArtArrived;

    /// <summary>Measured frames drawn while the refilled atlas's glyphs were still coming back.</summary>
    internal int FramesWhileTheGlyphsCameBack => _framesWhileTheGlyphsCameBack;

    /// <summary>
    /// Whether a measured frame has drawn the readouts with the atlas whole: false from the refill until its
    /// glyphs are back, which is what the readouts' own counts in the report are taken from.
    /// </summary>
    internal bool AMeasuredFrameHasSeenTheWholeAtlas => _leastGlyphsDrawn != int.MaxValue;

    /// <summary>Whether the last frame was drawn while a refilled atlas's glyphs were still coming back.</summary>
    internal bool GlyphsAreComingBack =>
        _text is { Report: var text } && (text.Atlas.Pending > 0 || text.PagesWaitingForTheGpu > 0);

    /// <summary>The fonts the glyph thread has read, which is three once the one read while drawing is in.</summary>
    internal int FontsRead => Volatile.Read(ref _fontsRead);

    /// <summary>The faces the readouts themselves draw: the body font and the heading font.</summary>
    private const int TheReadoutsOwnFonts = 2;

    /// <summary>
    /// The bytes the threads the frame hands work to have allocated: the ones that read and decode art files
    /// and carry pixels to the GPU, and the one that reads fonts and rasterizes glyphs. A measurement counts
    /// them apart from the frame thread's own, which allocates nothing
    /// (<see cref="BenchmarkScenario.TickThreadMustAllocateNothing"/>).
    /// </summary>
    internal long BytesTheLoadingThreadsAllocated =>
        _host.BytesTheLoadingThreadsAllocated + (_work?.BytesAllocated ?? 0);

    /// <summary>How many of the textures asked for could not be read or decoded.</summary>
    internal int ArtTexturesThatFailed
    {
        get
        {
            var failed = 0;
            foreach (var texture in _art.AskedFor)
            {
                if (texture.Failure is not null)
                {
                    failed++;
                }
            }

            return failed;
        }
    }

    /// <summary>
    /// What the pass found wrong with its resource work, one line each, every one of which fails the
    /// scenario: work that never happened inside the measured window, a texture that would not load, a
    /// texture a frame copied to the GPU itself, a frame that carried more bytes of upload than it was
    /// allowed, or a refill that left the readouts short of their glyphs for longer than a refill may cost.
    /// </summary>
    private List<string> WhatTheResourceWorkSays()
    {
        var faults = new List<string>();
        if (this.ArtTexturesThatFailed > 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{this.ArtTexturesThatFailed} of the {this.ArtTextures} textures could not be loaded: '{_art.AskedFor.First(texture => texture.Failure is not null).Failure?.Message}'."));
        }

        if (this.ArtTexturesOnTheGpu != this.ArtTextures || _framesWhileTheArtArrived == 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{this.ArtTexturesOnTheGpu} of the {this.ArtTextures} textures reached the GPU and {_framesWhileTheArtArrived} of the {_measuredFrames} measured frames were drawn while one was still on its way, so the frames were not all measured under the load."));
        }

        if (this.FontsRead <= TheReadoutsOwnFonts || _refillsSeen == 0)
        {
            faults.Add(FormattableString.Invariant(
                $"the measured frames read {this.FontsRead} fonts, {TheReadoutsOwnFonts} of them the readouts' own, and saw {_refillsSeen} refills of the glyph atlas, where a font read and a refill both belong inside the window."));
        }

        if (_framesWhileTheGlyphsCameBack is 0 or > MostFramesARefillMayCost)
        {
            faults.Add(FormattableString.Invariant(
                $"the refilled atlas left {_framesWhileTheGlyphsCameBack} measured frames short of their glyphs, where a refill costs between one and {MostFramesARefillMayCost} of them."));
        }

        if (_meshUpload is not { Finished: true })
        {
            faults.Add(FormattableString.Invariant(
                $"{_meshUpload?.Drawn ?? 0} of the {UploadRun.Count} new meshes and the replacement of the field's own geometry were not all carried to the GPU and drawn inside the measured window."));
        }

        if (_mostUploadBytesAFrame > _buffers.UploadBytesAFrame)
        {
            faults.Add(FormattableString.Invariant(
                $"a measured frame carried {_mostUploadBytesAFrame} bytes of upload where it is allowed {_buffers.UploadBytesAFrame}."));
        }

        if (_host.TexturesCarriedOffTheFrameThread < this.ArtTexturesOnTheGpu)
        {
            faults.Add(FormattableString.Invariant(
                $"{_host.TexturesCarriedOffTheFrameThread} textures were copied to the GPU away from the frames and {this.ArtTexturesOnTheGpu} art textures reached it, where a frame copies none of them itself."));
        }

        return faults;
    }

    // The mesh update the measured window carries: the merged mesh-upload shape, sixteen new meshes of the
    // field's own geometry and a replacement of the mesh every tile is drawn from (UploadRun). Made on the
    // frame the host first hands a renderer over, which is setup, and started on the first measured frame.
    private UploadRun TheMeshUpdateWaitingForItsFrame(IRenderer renderer) =>
        new(
            TimeProvider.System,
            renderer,
            _mesh.Mesh,
            _mesh.VertexPositions,
            _mesh.TexelCoordinates,
            _mesh.TriangleIndices,
            _buffers.UploadBytesAFrame);

    // Asked for once, on the thread the glyphs are rasterized on, as soon as the pass has measured a frame.
    // Each of the four is a queue or a flag: the file reads, the decodes, the uploads and the rasterizing all
    // happen on the threads that own them, over the measured frames that follow.
    private void AskForTheResourceWorkOfTheMeasuredWindow()
    {
        if (_resourceWorkAsked
            || Volatile.Read(ref _theRenderer) is not { } renderer
            || Volatile.Read(ref _measuredFrames) < ResourceWorkAtMeasuredFrame)
        {
            return;
        }

        _resourceWorkAsked = true;
        _art.AskForThem(renderer);
        _fonts.Register(FontReadWhileDrawing, _fontFile);
        _glyphs.RefillOnTheNextPass();
        _meshUpload!.Start();
    }

    // What the frame just drawn saw of the resource work, read off its own report: whether a texture was
    // still on its way, whether the refilled atlas's glyphs were still coming back, how many bytes of upload
    // the frame carried, and how many times the atlas has been emptied.
    private void ObserveTheResourceWorkThisFrameSaw()
    {
        // Skipped for want of its pixels is what a texture on its way is, whether its file is still waiting to be
        // decoded or its rows to be carried. Every sprite a whole frame skips is an art texture's
        // (ObserveWhatThisFrameDrew).
        if (_render.SpritesSkipped > 0)
        {
            _framesWhileTheArtArrived++;
        }

        var text = _text!.Report;
        if (this.GlyphsAreComingBack)
        {
            _framesWhileTheGlyphsCameBack++;
        }

        _refillsSeen = text.Atlas.Refills;
        _mostUploadBytesAFrame = Math.Max(_mostUploadBytesAFrame, _render.UploadedBytes);
        _meshUpload!.Observe(_render);
    }
}
