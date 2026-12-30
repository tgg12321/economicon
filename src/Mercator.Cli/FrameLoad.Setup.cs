// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Content;
using Mercator.Core;
using Mercator.Core.Jobs;
using Mercator.Host;
using Mercator.Platform;
using Mercator.Render;
using Mercator.Sim;
using Mercator.UI;
using SampleBasePack;
using SampleScene.Presentation;

namespace Mercator.Cli;

/// <summary>
/// How the combined frame is put together and brought to the point where a frame can be measured: the host
/// and the buffers it draws over, the sample's packs, look, world and session, and the setup frames that
/// carry every texture, the geometry and the whole glyph atlas to the GPU
/// (work/m4-frame-bench/goal.md, <c>frame-load</c>). None of it runs on a measured frame.
/// </summary>
internal sealed partial class FrameLoad
{
    /// <summary>How often either side of the sample's publication blocked, spun or retried handing it over.</summary>
    internal long PublicationWaits => _view.Handover.ReaderWaits + _view.Handover.SimWaits;

    /// <summary>
    /// How many meshes the setup replaced once the scene was whole: the first release of a buffer of the GPU's
    /// is the runtime's to pay for once, and no measured frame's.
    /// </summary>
    internal int MeshesReplacedInSetup { get; private set; }

    /// <summary>
    /// Builds the sample's world and session, opens both views, and draws until every resource the combined
    /// frame needs is on the GPU and the session has published a tick. Answers with the frame the pass runs.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The scene was never ready, in which case the message names what was unfinished - a texture, the
    /// geometry, the glyphs, a publication, or sprites the frame's own buffer refused.
    /// </exception>
    internal Action<long> Start(TimeProvider time)
    {
        _overlays = OrthographicCamera.OverPixels(_width, _height);
        _host.StartSimulation(
            Workers, OrderCapacity, OrderPayloadBytes, jobs => PlayTheSampleWorld(jobs, time));
        HostStart.Until(() => _host.Tick > 0);
        _host.QueueSpeed(Rate);
        HostStart.Until(() => _host.TryReadSpeed(out _appliedRate, out _));

        // The first frame is what makes the content's GPU resources, so the thread that rasterizes glyphs and
        // reads fonts exists only once there is a drawer for it to feed.
        var first = _host.NextFrame(Background);
        _work = new SceneWorkThread(SceneWorkThread.GlyphWork, RunOneGlyphPass);
        DrawUntilTheSceneIsReady(first);
        ReplaceTheGeometryOnce();

        // The tick the last setup frame drew, so what the scene says it is showing is true from the moment it
        // is ready and not only once a measured frame has run.
        ObserveTheTickThisFrameShowed(measured: false);
        _pass = new FramePass(
            Frame, Evidence, () => _render.CompletedFrame, _host.CompletedFrameTime, Drain, time);

        // Every stage of the host's own frame is then recorded inside the pass's frame zone, so a captured
        // hitch says which part of the frame was slow (Mercator.Host.FrameZones).
        _host.Profiler = _pass.Zones;
        return _pass.Tick;
    }

    /// <summary>
    /// Stops the session's ticks, so the frames go on drawing the tick it last published. For the test that
    /// shows the drawn tick follows the publication and not the frame count; a measured pass never pauses.
    /// </summary>
    internal void PauseTheSession()
    {
        _paused = true;
        _host.QueueSpeed(0);
        HostStart.Until(() => _host.TryReadSpeed(out _, out _));
    }

    // The host the combined frame draws through: an invisible target of the size asked for, over the
    // caller's own buffers, reading the pictures its materials name out of the sample's packs and the
    // benchmark's generated textures out of theirs.
    private static GameHost TheHost(
        JsonLinesLog log, FrameLoadBuffers buffers, int width, int height, PackSet packs, GeneratedArt art) =>
        new(
            log,
            new RendererSettings(buffers.FramesInFlight, buffers.SpritesAFrame, buffers.UploadBytesAFrame)
            {
                MeshInstancesPerFrame = buffers.MeshInstancesAFrame,
            },
            width,
            height,
            art: TheArtOfBothLoadsOfContent(packs, art));

    // Two loads of content, told apart by the pack a texture's own ID names: the sample's packs, read as any
    // game's are, and the folder the benchmark's hundred textures were generated into. A texture ID carries
    // its pack (PackArt), so there is nothing to resolve between the two.
    private static ArtSource TheArtOfBothLoadsOfContent(PackSet packs, GeneratedArt art)
    {
        var sample = new PackArt(packs.Lookup);
        var generated = art.Source;
        return id => string.Equals(id.Pack, GeneratedArt.Pack, StringComparison.Ordinal)
            ? generated(id)
            : sample.Open(id);
    }

    // The readouts' two fonts, both the benchmark font beside the binary: the screen draws the same face at
    // a body size and a heading size, as the text scene does. A third face of the same file is registered
    // while the measured frames run (FrameLoad.Resources).
    private static FontLibrary TheReadoutsFonts(JsonLinesLog log, ReadOnlyMemory<byte> file)
    {
        var fonts = new FontLibrary(
            TrueTypeFonts.Read, TextScreen.LargestFontBytes, log.CreateLogger("bench:text"));
        fonts.Register(TextScreen.BodyFontId, file);
        fonts.Register(TextScreen.HeadingFontId, file);
        return fonts;
    }

    // The sample's packs, or a failure naming where they were looked for and what was wrong with them:
    // nothing else the scene draws makes sense without its content.
    private static PackSet OpenThePacks(bool modded)
    {
        var roots = SamplePacks.RootsFor(modded, SamplePacks.BesideTheProgram);
        var packs = PackSet.Open(roots, playerOrder: SamplePacks.LoadOrderFor(modded));
        if (packs.Ok)
        {
            return packs;
        }

        var errors = string.Join("; ", packs.Errors.Select(error => error.Message));
        packs.Dispose();
        throw new InvalidOperationException(
            $"The sample's packs under '{string.Join("', '", roots)}' could not be loaded: {errors}");
    }

    // Reads the look of the sample's scene out of its packs, as the sample's own program does: the defs are
    // bound and checked here, on the thread that opened the packs, and the table a frame resolves a material
    // from comes out of that. The font file is read now, because the layout cannot measure the tick without
    // the face it gives.
    private static SceneLook TheLookOfTheSampleScene(
        PackSet packs, JsonLinesLog log, InputBindings bindings)
    {
        // The audio defs too: the sample's packs hold its sounds, though the scene plays none of them.
        IModule[] modules =
        [
            new EngineDefsModule(), new AudioDefsModule(), new SampleModule(), new FrameLoadModule(),
        ];
        var materials = new PackMaterials();
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), materials.Load, bindings.Load);
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                "The look of the sample's scene could not be read: "
                + string.Join("; ", load.Errors.Select(error => error.Message)));
        }

        var fonts = new FontLibrary(
            TrueTypeFonts.Read, SampleSceneLargestFontBytes, log.CreateLogger("bench:sample-text"));
        var registered = fonts.RegisterFromPacks(packs.Lookup, SceneView.TickFont);
        if (registered.Error is { } error)
        {
            throw new InvalidOperationException($"The sample's font could not be found in its packs: {error}.");
        }

        fonts.Load();
        if (!fonts.TryFace(registered.Font, out var face))
        {
            throw new InvalidOperationException("The sample's font was registered but never read.");
        }

        return new SceneLook(
            materials,
            new GlyphSupply(
                new GlyphAtlas(SampleSceneAtlasPageSize, pageCount: 1, padding: 1),
                fonts,
                SampleSceneGlyphPixelsPerFrame,
                log.CreateLogger("bench:sample-text")),
            registered.Font,
            face);
    }

    // The sample's own numbers for its tick's text, which its program states: room for a font file of any
    // size a pack beside the program ships, a page enough for the tick's digits, and every digit of a tick
    // rasterized in one pass.
    private const int SampleSceneLargestFontBytes = 1 << 20;
    private const int SampleSceneAtlasPageSize = 256;
    private const int SampleSceneGlyphPixelsPerFrame = 4_096;

    // The sample's world and session, built on the pool the host made, with both views opened on the thread
    // that owns the world: the sample's first, because it gives the scene and interface passes their cameras.
    private SessionPort PlayTheSampleWorld(JobScheduler jobs, TimeProvider time)
    {
        var world = new WorldBuilder([new SampleSceneModule()])
        {
            Seed = new WorldSeed(1),
            Time = time,
            Log = _log,
            Metrics = _metrics,
            Jobs = jobs,
            Profiler = new Profiler(time, capacity: 8),
            ChunkSize = 16,
            MaximumLiveEntityIds = SampleSceneModule.DefaultFigures,
            TimedTickCapacity = 1,
        }.Build();
        _view.Open(_host, world);
        _host.OpenView(LoadView, DrawTheLoad);
        var session = OnePlayerSession.Over(world, null);
        return new SessionPort(session.TryAdvance, session.Submit, () => session.Tick, world.StateHashNow);
    }

    // Frames and glyph passes in turn until every texture, the geometry and the whole atlas are on the GPU
    // and the session has published a tick. No frame waits for a resource: each draws what has arrived and
    // asks the glyph thread for the rest, which is the policy a game keeps (design section 4.2). The frames
    // here are setup and are not measured.
    private void DrawUntilTheSceneIsReady(FrameReport report)
    {
        for (var frame = 0; frame < MostSetupFrames; frame++)
        {
            if (WhatTheSceneIsMissing(report) is { Length: 0 })
            {
                _setupFrames = frame;
                return;
            }

            if (_work!.Failure is { } failure)
            {
                throw new InvalidOperationException(
                    "The combined frame could not rasterize its glyphs.", failure);
            }

            report = _host.NextFrame(Background);
            _work.Wake();
        }

        throw new InvalidOperationException(
            $"The combined frame was not ready after {MostSetupFrames} frames: "
            + WhatTheSceneIsMissing(report));
    }

    // The field's own geometry sent again, exactly as the measured window will send it, so that the version it
    // displaces is the first buffer of the GPU's this process releases. The runtime charges the thread that
    // makes that first call 32 bytes. The window still displaces a version of its own, so a replacement that
    // allocated every time would still break the zero-byte rule there.
    private void ReplaceTheGeometryOnce()
    {
        _mesh.SendTheGeometry();
        for (var frame = 0; frame < MostSetupFrames && _mesh.Pending; frame++)
        {
            _host.NextFrame(Background);
        }

        _mesh.ThrowIfTheGeometryFailed();
        if (_mesh.Pending)
        {
            throw new InvalidOperationException(
                $"The combined frame's geometry was not replaced after {MostSetupFrames} frames.");
        }

        MeshesReplacedInSetup++;
    }

    // What a setup frame is still waiting for, in the words its failure prints. Empty once the frame holds
    // the whole scene.
    private string WhatTheSceneIsMissing(FrameReport report)
    {
        var missing = new List<string>(6);
        if (!_sprites.Ready)
        {
            missing.Add("the moving sprites' textures had not reached the GPU");
        }

        if (!_mesh.Ready)
        {
            missing.Add("the mesh geometry had not reached the GPU");
        }

        if (_view.Readiness is { Ready: false } readiness)
        {
            missing.Add($"the sample's scene was unfinished: {readiness.Unfinished()}");
        }

        if (_text?.Report.GlyphsDrawn != TextScreen.Glyphs || _text.Report.PagesWaitingForTheGpu > 0)
        {
            missing.Add(FormattableString.Invariant(
                $"{_text?.Report.GlyphsDrawn ?? 0} of the readouts' {TextScreen.Glyphs} glyphs were drawn and {_text?.Report.PagesWaitingForTheGpu ?? 0} atlas pages were still on their way"));
        }

        if (_host.Report.PublicationTick is null)
        {
            missing.Add("the sample's session had published no tick");
        }

        // A sprite whose picture or geometry has not arrived is skipped and counted; one past the frame's own
        // buffer is refused outright by the renderer, which ends the run where it happens rather than here.
        if (report.SpritesSkipped > 0 || report.MeshInstancesSkipped > 0)
        {
            missing.Add(FormattableString.Invariant(
                $"the frame skipped {report.SpritesSkipped} sprites and {report.MeshInstancesSkipped} mesh instances for want of a picture or geometry"));
        }

        return string.Join("; ", missing);
    }

    // The renderer carries a mesh replacement and a texture's rows to the GPU over the frames that follow and
    // refuses to release either while it is still writing to it, so a scene thrown away before its copies
    // landed draws empty frames until they have. The load's own view comes off first: these draw nothing of it.
    private void DrawUntilTheGpuHasEverything()
    {
        _meshUpload?.StopTheWorker();
        if (!this.TheGpuIsStillBeingFed)
        {
            return;
        }

        _host.CloseView(LoadView);
        for (var frame = 0; frame < MostSetupFrames && this.TheGpuIsStillBeingFed; frame++)
        {
            _host.NextFrame(Background);
        }
    }

    // The field's own mesh, every mesh the measured window's update made, and the pages the refilled atlas
    // sent: a pass cut short leaves any of them half carried over, and the renderer will not release a mesh
    // or a texture it is still writing to.
    private bool TheGpuIsStillBeingFed =>
        _mesh.Pending || (_meshUpload?.Pending ?? false) || _text?.Report.PagesWaitingForTheGpu > 0;
}
