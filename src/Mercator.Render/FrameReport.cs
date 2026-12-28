// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace Mercator.Render;

/// <summary>
/// What one frame drew and how long it took, so an agent can see a frame without a window
/// (goal.md, Visibility). A renderer fills the same report every frame and hands it back from
/// <see cref="IRenderer.EndFrame"/>: it holds the frame that has just ended until the next one ends, so a
/// caller that keeps the numbers past that copies them out or asks for <see cref="ToJson"/>.
/// </summary>
public sealed class FrameReport
{
    private readonly PassReport[] _passes = new PassReport[SpriteQueue.PassCount];

    internal FrameReport(string? backend, string? device, string sceneDepth)
    {
        Backend = backend;
        Device = device;
        SceneDepth = sceneDepth;
    }

    /// <summary>
    /// SDL's name for the GPU backend the frame was drawn on: direct3d12, vulkan or metal. Null for a
    /// renderer on an app with no GPU device. Fixed for the renderer's life, so it costs a frame nothing.
    /// </summary>
    public string? Backend { get; }

    /// <summary>The name the driver gives the device the frame was drawn on, for reports only.</summary>
    public string? Device { get; }

    /// <summary>
    /// The depth format the scene pass drew against: d32_float where the device offered it, and d16_unorm on
    /// a device that did not. Fixed for the renderer's life, so it costs a frame nothing.
    /// </summary>
    public string SceneDepth { get; }

    /// <summary>
    /// The sun and the ambient light the scene pass was given this frame (<see cref="IRenderer.UseLight"/>),
    /// or null for a frame that was given none and so drew no lit mesh.
    /// </summary>
    public SceneLight? SceneLight { get; private set; }

    /// <summary>One-based number of the frame just handed to the GPU.</summary>
    public long SubmittedFrame { get; private set; }

    /// <summary>Frame measured by FrameTime, or zero before any observed completion.</summary>
    public long CompletedFrame { get; private set; }

    /// <summary>Fences still unsignalled when queried just after submission, including this frame.</summary>
    public int UnfinishedFrames { get; private set; }

    /// <summary>
    /// How long the frame blocked at its start waiting for the oldest frame in flight to complete, which is
    /// GPU time inside the caller's own CPU frame and none of the renderer's
    /// <see cref="CpuTimeToSubmit"/>. Zero for a frame that found a slot free. A run that judges the CPU
    /// frame rather than the GPU-inclusive interval takes this out of it, so a slow driver cannot read as
    /// slow CPU work (work/m4-frame-bench/goal.md, nightly CPU statistics).
    /// </summary>
    public TimeSpan WaitedForAFrameInFlight { get; private set; }

    /// <summary>
    /// How long the frame blocked inside its submission waiting for the window to hand it the next image to
    /// show, which is the display's own pacing inside the caller's CPU frame and none of the engine's work.
    /// Zero for a frame drawn into an offscreen target, which has no display to wait for. A run that judges
    /// the CPU frame takes this out of it as it does <see cref="WaitedForAFrameInFlight"/>, so a frame held
    /// back by a screen refresh cannot read as slow engine work
    /// (work/even-frames/progress.md, the T1 decision record).
    /// </summary>
    public TimeSpan WaitedForTheWindowsNextImage { get; private set; }

    /// <summary>
    /// How much of <see cref="CpuTimeToSubmit"/> went inside the one call that hands the command buffer to
    /// the driver, which on a window is where SDL shows the picture. A run that judges the CPU frame takes
    /// this out of it as it does the two waits above: a window's pacing blocks in this call on every frame
    /// whose slot <see cref="WaitedForAFrameInFlight"/> found already free, and a display's refresh must not
    /// read as engine work wherever the driver chose to put it. What the call itself costs the CPU is in the
    /// span as well, and a pass judged on its frames' completion intervals - every offscreen pass - counts
    /// that cost in full (work/moment-report-frame/progress.md, T6).
    /// </summary>
    public TimeSpan SpentInsideTheSubmission { get; private set; }

    internal void Submission(long frame, int unfinished)
    {
        SubmittedFrame = frame;
        UnfinishedFrames = unfinished;
    }

    internal void Completion(long frame, TimeSpan elapsed, FenceObservation observation)
    {
        CompletedFrame = frame;
        FrameTime = elapsed;
        Observation = observation;
    }

    /// <summary>How late the engine saw each GPU completion it has retired (<see cref="FenceObservation"/>).</summary>
    public FenceObservation Observation { get; private set; }

    /// <summary>
    /// Zero until a completion is observed. For the latest completed frame,
    /// the interval between the GPU finishing the frame before this one and the GPU finishing this one, which
    /// is the engine's frame time: work the GPU did after the CPU was done is in it, and so is anything the
    /// caller did between the two frames. The first frame a renderer runs has no frame before it, so its own
    /// start stands in (work/m4-render-core/progress.md, T5).
    /// </summary>
    public TimeSpan FrameTime { get; private set; }

    /// <summary>
    /// The CPU's part of this frame: from the start of <see cref="IRenderer.BeginFrame(OffscreenTarget, Rgba, int)"/> until its commands
    /// had been handed to the GPU.
    /// </summary>
    public TimeSpan CpuTimeToSubmit { get; private set; }

    /// <summary>How wide the target this frame drew into is, in pixels.</summary>
    public int TargetWidth { get; private set; }

    /// <summary>How tall the target this frame drew into is, in pixels.</summary>
    public int TargetHeight { get; private set; }

    /// <summary>
    /// Sprites the frame was given but did not draw, which today are the sprites whose texture had not
    /// finished being carried to the GPU (<see cref="Texture.IsReady"/>).
    /// </summary>
    public int SpritesSkipped { get; private set; }

    /// <summary>The frame's passes, in the order the frame ran them (<see cref="RenderPass"/>).</summary>
    public ReadOnlySpan<PassReport> Passes => _passes;

    /// <summary>How many times the whole frame told the GPU to draw.</summary>
    public int DrawCalls { get; private set; }

    /// <summary>How many batches the whole frame drew.</summary>
    public int Batches { get; private set; }

    public int MeshInstancesDrawn => _passes[(int)RenderPass.Scene].MeshInstancesDrawn;

    public int MeshInstancesSkipped => _passes[(int)RenderPass.Scene].MeshInstancesSkipped;

    public int MeshBatches => _passes[(int)RenderPass.Scene].MeshBatches;

    public int MeshDrawCalls => _passes[(int)RenderPass.Scene].MeshDrawCalls;

    public int MeshUploadedBytes => _passes[(int)RenderPass.Scene].MeshUploadedBytes;

    public int MeshesPending => _passes[(int)RenderPass.Scene].MeshesPending;

    /// <summary>
    /// How many cells the record sets the scene drew lit meshes from held between them
    /// (<see cref="PassReport.CellsInRecordSets"/>).
    /// </summary>
    public int CellsInRecordSets => _passes[(int)RenderPass.Scene].CellsInRecordSets;

    /// <summary>
    /// How many bytes of per-cell records this frame carried to the GPU
    /// (<see cref="PassReport.CellRecordBytesUploaded"/>).
    /// </summary>
    public int CellRecordBytesUploaded => _passes[(int)RenderPass.Scene].CellRecordBytesUploaded;

    /// <summary>How many sprites the whole frame drew.</summary>
    public int SpritesDrawn { get; private set; }

    /// <summary>How many line segments the whole frame drew (<see cref="IRenderer.DrawLine"/>).</summary>
    public int LineSegmentsDrawn { get; private set; }

    /// <summary>How many runs of neighbouring line segments the whole frame drew.</summary>
    public int LineBatches { get; private set; }

    /// <summary>How many times the whole frame told the GPU to draw line segments.</summary>
    public int LineDrawCalls { get; private set; }

    /// <summary>
    /// How many bytes of texture and mesh uploads this frame carried to the GPU, which is at most the renderer's
    /// per-frame share of an upload (<see cref="RendererSettings.UploadBytesPerFrame"/>).
    /// </summary>
    public int UploadedBytes { get; private set; }

    /// <summary>
    /// Textures asked for by their <c>pack:name</c> ID that are waiting to be loaded or are being loaded now
    /// (<see cref="IRenderer.LoadTexture"/>). Counted as of the end of this frame, not over the frame.
    /// </summary>
    public int TexturesPending { get; private set; }

    /// <summary>Textures asked for by their ID whose file has been decoded and handed to the uploader.</summary>
    public int TexturesLoaded { get; private set; }

    /// <summary>
    /// Textures asked for by their ID whose file could not be read or decoded, whose sprites are skipped
    /// (<see cref="ArtTexture.Failure"/> says why for each).
    /// </summary>
    public int TexturesFailed { get; private set; }

    /// <summary>
    /// The report as one JSON object, with each pass in the order it ran. Built here and nowhere else, so a
    /// frame that is only measured never pays for it.
    /// </summary>
    public string ToJson()
    {
        var bytes = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(bytes))
        {
            json.WriteStartObject();
            json.WriteString("backend", Backend);
            json.WriteString("device", Device);
            json.WriteString("sceneDepth", SceneDepth);
            WriteTheSceneLight(json);
            json.WriteNumber("submittedFrame", SubmittedFrame);
            json.WriteNumber("completedFrame", CompletedFrame);
            json.WriteNumber("unfinishedFrames", UnfinishedFrames);
            json.WriteNumber("frameTimeMilliseconds", FrameTime.TotalMilliseconds);
            json.WriteNumber("cpuTimeToSubmitMilliseconds", CpuTimeToSubmit.TotalMilliseconds);
            json.WriteNumber(
                "spentInsideTheSubmissionMilliseconds", SpentInsideTheSubmission.TotalMilliseconds);
            json.WriteNumber("waitedForAFrameInFlightMilliseconds", WaitedForAFrameInFlight.TotalMilliseconds);
            json.WriteNumber(
                "waitedForTheWindowsNextImageMilliseconds", WaitedForTheWindowsNextImage.TotalMilliseconds);
            json.WriteStartObject("fenceObservation");
            json.WriteNumber("frames", Observation.Frames);
            json.WriteNumber("delayMilliseconds", Observation.Delay.TotalMilliseconds);
            json.WriteNumber("meanDelayMilliseconds", Observation.Mean.TotalMilliseconds);
            json.WriteNumber("longestDelayMilliseconds", Observation.Longest.TotalMilliseconds);
            json.WriteEndObject();
            json.WriteNumber("targetWidth", TargetWidth);
            json.WriteNumber("targetHeight", TargetHeight);
            json.WriteNumber("drawCalls", DrawCalls);
            json.WriteNumber("batches", Batches);
            WriteMesh(json, _passes[(int)RenderPass.Scene]);
            json.WriteNumber("spritesDrawn", SpritesDrawn);
            json.WriteNumber("spritesSkipped", SpritesSkipped);
            WriteLines(json, LineSegmentsDrawn, LineBatches, LineDrawCalls);
            json.WriteNumber("uploadedBytes", UploadedBytes);
            json.WriteNumber("texturesPending", TexturesPending);
            json.WriteNumber("texturesLoaded", TexturesLoaded);
            json.WriteNumber("texturesFailed", TexturesFailed);
            WriteThePasses(json);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    // The light the scene drew with, as the direction the shader was given and the two colours' own bytes.
    private void WriteTheSceneLight(Utf8JsonWriter json)
    {
        if (SceneLight is not { } light)
        {
            json.WriteNull("sceneLight");
            return;
        }

        json.WriteStartObject("sceneLight");
        WriteDirection(json, "toTheSun", light.UnitToTheSun);
        WriteColour(json, "sunColour", light.SunColour);
        WriteColour(json, "ambientColour", light.AmbientColour);
        json.WriteEndObject();
    }

    private static void WriteDirection(Utf8JsonWriter json, string name, Vector3 direction)
    {
        json.WriteStartArray(name);
        json.WriteNumberValue(direction.X);
        json.WriteNumberValue(direction.Y);
        json.WriteNumberValue(direction.Z);
        json.WriteEndArray();
    }

    private static void WriteColour(Utf8JsonWriter json, string name, Rgba colour)
    {
        json.WriteStartArray(name);
        json.WriteNumberValue(colour.Red);
        json.WriteNumberValue(colour.Green);
        json.WriteNumberValue(colour.Blue);
        json.WriteNumberValue(colour.Alpha);
        json.WriteEndArray();
    }

    /// <summary>Takes the frame that has just ended, over the frame the report held before.</summary>
    internal void Fill(
        TimeSpan cpuTimeToSubmit,
        TimeSpan spentInsideTheSubmission,
        TimeSpan waitedForAFrameInFlight,
        TimeSpan waitedForTheWindowsNextImage,
        int targetWidth,
        int targetHeight,
        int spritesSkipped,
        int uploadedBytes,
        int texturesPending,
        int texturesLoaded,
        int texturesFailed,
        SceneLight? sceneLight,
        ReadOnlySpan<PassReport> passes)
    {
        CpuTimeToSubmit = cpuTimeToSubmit;
        SpentInsideTheSubmission = spentInsideTheSubmission;
        WaitedForAFrameInFlight = waitedForAFrameInFlight;
        WaitedForTheWindowsNextImage = waitedForTheWindowsNextImage;
        TargetWidth = targetWidth;
        TargetHeight = targetHeight;
        SpritesSkipped = spritesSkipped;
        UploadedBytes = uploadedBytes;
        TexturesPending = texturesPending;
        TexturesLoaded = texturesLoaded;
        TexturesFailed = texturesFailed;
        SceneLight = sceneLight;
        passes.CopyTo(_passes);
        TotalThePasses();
    }

    // What the frame drew across all of its passes, summed once the passes are in.
    private void TotalThePasses()
    {
        DrawCalls = 0;
        Batches = 0;
        SpritesDrawn = 0;
        LineSegmentsDrawn = 0;
        LineBatches = 0;
        LineDrawCalls = 0;
        foreach (var pass in _passes)
        {
            DrawCalls += pass.DrawCalls;
            Batches += pass.Batches;
            SpritesDrawn += pass.SpritesDrawn;
            LineSegmentsDrawn += pass.LineSegmentsDrawn;
            LineBatches += pass.LineBatches;
            LineDrawCalls += pass.LineDrawCalls;
        }
    }

    private void WriteThePasses(Utf8JsonWriter json)
    {
        json.WriteStartArray("passes");
        foreach (var pass in _passes)
        {
            json.WriteStartObject();
            json.WriteString("pass", NameOf(pass.Pass));
            json.WriteNumber("cpuTimeToRecordMilliseconds", pass.CpuTimeToRecord.TotalMilliseconds);
            json.WriteNumber("drawCalls", pass.DrawCalls);
            json.WriteNumber("batches", pass.Batches);
            WriteMesh(json, pass);
            json.WriteNumber("spritesDrawn", pass.SpritesDrawn);
            WriteLines(json, pass.LineSegmentsDrawn, pass.LineBatches, pass.LineDrawCalls);
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    private static void WriteLines(Utf8JsonWriter json, int segments, int batches, int drawCalls)
    {
        json.WriteNumber("lineSegmentsDrawn", segments);
        json.WriteNumber("lineBatches", batches);
        json.WriteNumber("lineDrawCalls", drawCalls);
    }

    private static void WriteMesh(Utf8JsonWriter json, PassReport pass)
    {
        json.WriteNumber("meshInstancesDrawn", pass.MeshInstancesDrawn);
        json.WriteNumber("meshInstancesSkipped", pass.MeshInstancesSkipped);
        json.WriteNumber("meshBatches", pass.MeshBatches);
        json.WriteNumber("meshDrawCalls", pass.MeshDrawCalls);
        json.WriteNumber("meshUploadedBytes", pass.MeshUploadedBytes);
        json.WriteNumber("meshesPending", pass.MeshesPending);
        json.WriteNumber("cellsInRecordSets", pass.CellsInRecordSets);
        json.WriteNumber("cellRecordBytesUploaded", pass.CellRecordBytesUploaded);
    }

    // The JSON name of a pass, written out rather than taken from the enum, so a reader of the JSON does not
    // depend on how the engine spells its members.
    private static string NameOf(RenderPass pass) => pass switch
    {
        RenderPass.Shadows => "shadows",
        RenderPass.Scene => "scene",
        RenderPass.Overlays => "overlays",
        RenderPass.Ui => "ui",
        _ => throw new ArgumentOutOfRangeException(nameof(pass), pass, "The frame has no such pass."),
    };
}
