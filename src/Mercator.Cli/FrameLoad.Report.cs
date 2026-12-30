// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Text;
using System.Text.Json;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Render;
using SampleBasePack;

namespace Mercator.Cli;

/// <summary>
/// What the combined frame reports about the pass it has just run, and what it found wrong with it. Read
/// once, after the measured frames, so nothing here is measured.
/// </summary>
internal sealed partial class FrameLoad
{
    /// <summary>
    /// The sprites one whole frame draws into the scene pass: the field's moving sprites, the sample's
    /// figures, and the mesh field's horizon line.
    /// </summary>
    internal int ScenePassSprites =>
        _sprites.Sprites + SampleSceneModule.DefaultFigures + MeshField.SpritesInTheScenePass;

    /// <summary>
    /// The mesh instances one whole frame draws: one a tile of the field, and the patch of ground under each
    /// of the sample's figures.
    /// </summary>
    internal int MeshInstances => _mesh.Instances + SampleSceneModule.DefaultFigures;

    /// <summary>Which of the sample's two startup variants this pass composed.</summary>
    internal string Variant => _modded ? "data-mod" : "base";

    /// <summary>
    /// What the pass found wrong with itself, one line each, every one of which fails the scenario: a
    /// measured frame that drew less than the whole composition, a frame that waited for its own submission,
    /// a frame that drew no published tick, a publication read that waited, a session that never moved on,
    /// or a resource the scene draws with that failed.
    /// </summary>
    internal IReadOnlyList<string> Faults()
    {
        var faults = new List<string>();
        if (_measuredFrames == 0)
        {
            faults.Add("the pass measured no frame at all.");
            return faults;
        }

        if (_framesShortOfTheWholeScene != 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{_framesShortOfTheWholeScene} of {_measuredFrames} measured frames drew less than the whole scene: the fewest held {_leastScenePassSprites} of {this.ScenePassSprites} scene sprites, {_leastOverlayPassSprites} overlay sprites, {_leastUiPassSprites} interface sprites and {_leastGlyphsDrawn} of {TextScreen.Glyphs} glyphs, and the worst refused {_mostSpritesSkipped} sprites and {_mostMeshInstancesSkipped} mesh instances."));
        }

        faults.AddRange(this.WhatTheResourceWorkSays());

        if (_frameWaits != 0 || _framesWithNoPublicationTick != 0 || this.PublicationWaits != 0)
        {
            faults.Add(FormattableString.Invariant(
                $"{_frameWaits} of {_measuredFrames} measured frames waited for their own submission, {_framesWithNoPublicationTick} drew no published tick, and the publication waited {this.PublicationWaits} times."));
        }

        // A paused pass is a test's, never a measured one: the acceptance's own proof is that the frames
        // drew publications the session moved on through.
        if (!_paused && _lastShownTick <= _firstShownTick)
        {
            faults.Add(FormattableString.Invariant(
                $"the {_measuredFrames} measured frames all drew tick {_lastShownTick}, so nothing proves the views follow the session's own publications."));
        }

        if (_appliedRate != Rate)
        {
            faults.Add(FormattableString.Invariant(
                $"the host applied {_appliedRate} ticks a second where the scene asked for {Rate}."));
        }

        if (_view.Readiness.Failure is { } failure)
        {
            faults.Add($"a resource of the sample's scene failed: '{failure.Message}'.");
        }

        if (_work?.Failure is { } threw)
        {
            faults.Add($"a glyph pass threw {threw.GetType().Name} on the thread it ran on: '{threw.Message}'.");
        }

        return faults;
    }

    /// <summary>
    /// What the pass was measured under beyond the machine, which its baseline is stored under: the backend
    /// the frames were really drawn on, the size of the frame and the frames it left in flight. Read after
    /// the pass, because the backend is the device's answer and not the scene's wish (T8).
    /// </summary>
    internal string MeasuredUnder() =>
        DrawnUnder.Line(_host.GpuBackend, _width, _height, _buffers.FramesInFlight);

    /// <summary>
    /// The frame the pass last drew, written as a PNG where <c>econ bench --pictures</c> asked for it, and
    /// that path back. The whole picture is read off the GPU into a buffer of its own size, so this is the
    /// last thing a pass does and never part of a measured frame: nothing here runs on the frame path
    /// (goal.md, *Visibility*).
    /// </summary>
    /// <exception cref="IOException">The folder or the file could not be written.</exception>
    internal string SavePicture(string path)
    {
        var pixels = new byte[checked(_width * _height * OffscreenTarget.BytesPerPixel)];
        _host.ReadPixels(pixels);
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
        }

        using var destination = File.Create(path);
        new PngEncoder().WriteRgba(destination, _width, _height, pixels);
        return path;
    }

    /// <summary>What the pass ran and what it saw, as one JSON object nested under the scenario's row.</summary>
    internal string Report()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteString("backend", _host.GpuBackend);
            json.WriteString("device", _host.GpuDevice);
            json.WriteString("sdlVersion", App.SdlVersion);
            json.WriteString("presentMode", "offscreen");
            json.WriteString("variant", this.Variant);
            json.WriteNumber("targetWidth", _width);
            json.WriteNumber("targetHeight", _height);
            WriteThePacks(json);
            WriteTheBuffers(json);
            WriteWhatEveryFrameDrew(json);
            WriteTheResourceWork(json);
            WriteTheMeasuredFrames(json);
            json.WritePropertyName("frame");
            json.WriteRawValue(_host.Report.ToJson());
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    // The packs the variant loaded, in load order, by the IDs they call themselves: a run says which content
    // it drew and not only that it drew some (goal.md, Visibility).
    private void WriteThePacks(Utf8JsonWriter json)
    {
        json.WriteStartArray("packs");
        foreach (var pack in _packs.Packs)
        {
            json.WriteStringValue(pack.Manifest.Id.ToString());
        }

        json.WriteEndArray();
    }

    // Every buffer the combined scene reserved, named so a reader can tell what the frame was given from what
    // it drew. Exceeding one of them is a fault above and not a quietly shorter frame
    // (goal.md, frame-load, the caller-owned buffers).
    private void WriteTheBuffers(Utf8JsonWriter json)
    {
        json.WriteStartObject("buffers");
        json.WriteNumber("framesInFlight", _buffers.FramesInFlight);
        json.WriteNumber("spritesAFrame", _buffers.SpritesAFrame);
        json.WriteNumber("meshInstancesAFrame", _buffers.MeshInstancesAFrame);
        json.WriteNumber("uploadBytesAFrame", _buffers.UploadBytesAFrame);
        json.WriteNumber("publicationBuffers", _buffers.PublicationBuffers);
        json.WriteNumber("publicationRows", _buffers.PublicationRows);
        json.WriteNumber("atlasPageSize", TextScreen.CachedPageSize);
        json.WriteNumber("glyphPixelsAPass", TextScreen.PixelBudgetPerFrame);
        json.WriteEndObject();
    }

    // What the measured window's loading, uploads and refill really did, read off the frames' own reports:
    // the textures, the fonts, the atlas and the meshes, and the frames each of them was still arriving in
    // (goal.md, "Loading and refill remain inside the measured proof").
    private void WriteTheResourceWork(Utf8JsonWriter json)
    {
        json.WriteStartObject("resourceWorkInTheMeasuredWindow");
        json.WriteNumber("askedAtMeasuredFrame", ResourceWorkAtMeasuredFrame);
        json.WriteNumber("artTextures", this.ArtTextures);
        json.WriteNumber("artTextureSide", EngineSuite.ArtLoadTextureSide);
        json.WriteNumber("artTexturesDecoded", this.ArtTexturesDecoded);
        json.WriteNumber("artTexturesOnTheGpu", this.ArtTexturesOnTheGpu);
        json.WriteNumber("artTexturesFailed", this.ArtTexturesThatFailed);
        json.WriteNumber("framesWhileTheArtArrived", _framesWhileTheArtArrived);
        json.WriteNumber("leastArtSpritesAFrameDrew", _leastArtDrawn == int.MaxValue ? 0 : _leastArtDrawn);
        json.WriteNumber("fontsRead", this.FontsRead);
        json.WriteNumber("atlasRefills", _refillsSeen);
        json.WriteNumber("framesWhileTheGlyphsCameBack", _framesWhileTheGlyphsCameBack);
        json.WriteNumber(
            "leastGlyphsWhileTheAtlasRefilled",
            _leastGlyphsWhileTheAtlasRefilled == int.MaxValue ? 0 : _leastGlyphsWhileTheAtlasRefilled);
        json.WriteNumber("newMeshesDrawn", _meshUpload?.Drawn ?? 0);
        json.WriteBoolean("meshUpdateFinished", _meshUpload?.Finished ?? false);
        json.WriteNumber("mostUploadBytesAFrame", _mostUploadBytesAFrame);
        json.WriteNumber("uploadBytesAFrameAllowed", _buffers.UploadBytesAFrame);
        json.WriteNumber("texturesCarriedOffTheFrameThread", _host.TexturesCarriedOffTheFrameThread);
        json.WriteNumber("bytesTheLoadingThreadsAllocated", this.BytesTheLoadingThreadsAllocated);
        json.WriteEndObject();
    }

    // The whole inventory as one frame held it, read off the frames' own reports: a scene summed from
    // separate passes would reach these numbers too, which is why the counts are the least any single
    // measured frame drew and the most any of them refused.
    private void WriteWhatEveryFrameDrew(Utf8JsonWriter json)
    {
        json.WriteStartObject("everyMeasuredFrameDrew");
        json.WriteNumber("movingSprites", _sprites.Sprites);
        json.WriteNumber("spriteTextures", SpriteField.Textures);
        json.WriteNumber("figures", SampleSceneModule.DefaultFigures);
        json.WriteNumber("meshInstances", this.MeshInstances);
        json.WriteNumber("meshMaterials", MeshField.MaterialCount);
        json.WriteNumber("meshTrianglesAnInstance", MeshField.Across * MeshField.Down * 2);
        // The glyphs of the frames whose atlas was whole: a frame drawn while a refill's glyphs are coming
        // back draws fewer, and that number is the refill's own (resourceWorkInTheMeasuredWindow).
        json.WriteNumber("glyphs", _leastGlyphsDrawn == int.MaxValue ? 0 : _leastGlyphsDrawn);
        json.WriteNumber("changingGlyphs", TextScreen.ChangingGlyphs);
        json.WriteNumber("scenePassSprites", _leastScenePassSprites == int.MaxValue ? 0 : _leastScenePassSprites);
        json.WriteNumber(
            "overlayPassSprites", _leastOverlayPassSprites == int.MaxValue ? 0 : _leastOverlayPassSprites);
        json.WriteNumber("uiPassSprites", _leastUiPassSprites == int.MaxValue ? 0 : _leastUiPassSprites);
        json.WriteNumber("spritesSkipped", _mostSpritesSkipped);
        json.WriteNumber("meshInstancesSkipped", _mostMeshInstancesSkipped);
        json.WriteNumber("framesShortOfTheWholeScene", _framesShortOfTheWholeScene);
        json.WriteEndObject();
    }

    // What the measured frames showed and whether any of them waited: the publication tick the first and the
    // last of them drew, how many drew none at all, and the slowest completed frame as it was submitted.
    private void WriteTheMeasuredFrames(Utf8JsonWriter json)
    {
        json.WriteNumber("workers", Workers);
        json.WriteNumber("requestedRate", Rate);
        json.WriteNumber("appliedRate", _appliedRate);
        json.WriteBoolean("sessionPaused", _paused);
        json.WriteNumber("setupFrames", _setupFrames);
        json.WriteNumber("warmUpFrames", this.WarmupFrames);
        json.WriteNumber("measuredFrames", _measuredFrames);
        json.WriteNumber("measuredFramesAsked", Measured);
        json.WriteNumber("firstShownTick", _firstShownTick);
        json.WriteNumber("lastShownTick", _lastShownTick);
        json.WriteNumber("framesWithNoPublicationTick", _framesWithNoPublicationTick);
        json.WriteNumber("frameWaits", _frameWaits);
        json.WriteNumber("publicationWaits", _view.Handover.ReaderWaits);
        json.WriteNumber("simWaits", _view.Handover.SimWaits);
        json.WriteNumber("measuredCompletions", _pass?.Completions ?? 0);

        // What the judged statistics took out of those frames: the nightly judges the CPU frame less the wait
        // a frame in flight put in it, so a reader can see how much of the window was that wait (goal.md,
        // nightly CPU statistics, and *Visibility*).
        json.WriteNumber(
            "waitedForFramesInFlightMilliseconds",
            (_pass?.WaitedForFramesInFlight ?? TimeSpan.Zero).TotalMilliseconds);
        var slowest = _pass?.Slowest ?? default;
        json.WriteStartObject("slowestCompletedFrame");
        json.WriteNumber("submittedFrame", slowest.SubmittedFrame);
        if (slowest.ShownTick is { } tick)
        {
            json.WriteNumber("shownTick", tick);
        }
        else
        {
            json.WriteNull("shownTick");
        }

        json.WriteNumber("frameTimeMilliseconds", (_pass?.SlowestFrameTime ?? TimeSpan.Zero).TotalMilliseconds);
        json.WriteNumber("cpuFrameTimeMilliseconds", slowest.CpuFrameTime.TotalMilliseconds);
        json.WriteNumber("cpuTimeToSubmitMilliseconds", slowest.CpuTimeToSubmit.TotalMilliseconds);
        json.WriteNumber("drawCalls", slowest.DrawCalls);
        json.WriteNumber("spritesDrawn", slowest.SpritesDrawn);
        json.WriteNumber("meshInstancesDrawn", slowest.MeshInstancesDrawn);
        json.WriteEndObject();
    }
}
