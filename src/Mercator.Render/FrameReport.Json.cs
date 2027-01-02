// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Mercator.Content;

namespace Mercator.Render;

// The frame report as JSON, which is how an agent reads a frame without a window
// (.claude/rules/visibility.md). Nothing here is written unless ToJson is called, so a frame that is only
// measured never pays for it.
public sealed partial class FrameReport
{
    internal PackShader[] Shaders { get; set; } = [];
    internal ImmutableArray<ContentError> ShaderRefusals { get; set; } = [];

    private void WriteShaders(Utf8JsonWriter json)
    {
        json.WriteStartArray("shaders");
        foreach (var shader in Shaders)
        {
            shader.WriteJson(json);
        }

        json.WriteEndArray();
        json.WriteNumber("shaderRefusalCount", ShaderRefusals.Length);
        json.WriteStartArray("shaderRefusals");
        foreach (var error in ShaderRefusals.Take(32))
        {
            error.WriteJson(json);
        }

        json.WriteEndArray();
    }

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
            json.WriteNumber("samplesPerPixel", SamplesPerPixel);
            WriteTheBrightScene(json);
            json.WriteNumber("frameThread", FrameThread);
            WriteLight(json, "sceneLight", SceneLight);
            WriteTheViews(json);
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
            WriteTheTextures(json);
            json.WriteNumber("cellRecordHandOversRefused", CellRecordHandOversRefused);
            WriteShaders(json);
            WriteThePasses(json);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(bytes.WrittenSpan);
    }

    private void WriteTheTextures(Utf8JsonWriter json)
    {
        json.WriteNumber("texturesPending", TexturesPending);
        json.WriteNumber("texturesLoaded", TexturesLoaded);
        json.WriteNumber("texturesFailed", TexturesFailed);
    }

    private void WriteTheBrightScene(Utf8JsonWriter json)
    {
        json.WriteString("brightPicture", BrightPicture);
        if (BrightScene is not { } scene)
        {
            json.WriteNull("brightScene");
            return;
        }

        json.WriteStartObject("brightScene");
        json.WriteNumber("exposure", scene.Exposure);
        json.WriteNumber("bloomThreshold", scene.BloomThreshold);
        json.WriteNumber("bloomStrength", scene.BloomStrength);
        json.WriteNumber("bloomWidth", scene.BloomWidth);
        json.WriteBoolean("coarseBloom", scene.CoarseBloom);
        json.WriteNumber("views", BrightViews);
        json.WriteEndObject();
    }

    // The light the scene drew with, as the direction the shader was given and the two colours' own bytes.
    private void WriteTheViews(Utf8JsonWriter json)
    {
        json.WriteStartArray("sceneViews");
        foreach (var (where, light, eye, sky) in _views.AsSpan(0, _viewCount))
        {
            json.WriteStartObject();
            json.WriteNumber("left", where.Left);
            json.WriteNumber("top", where.Top);
            json.WriteNumber("width", where.Width);
            json.WriteNumber("height", where.Height);
            WriteDirection(json, "eye", eye);
            WriteLight(json, "light", light);
            json.WriteString("sky", sky?.ToString());
            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    private static void WriteLight(Utf8JsonWriter json, string name, SceneLight? given)
    {
        if (given is not { } light)
        {
            json.WriteNull(name);
            return;
        }

        json.WriteStartObject(name);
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
        json.WriteNumber("cellRecordsCheckedOnTheFrameThread", pass.CellRecordsCheckedOnTheFrameThread);
        json.WriteNumber("cellRecordsPackedOnThread", pass.CellRecordsPackedOnThread);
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
