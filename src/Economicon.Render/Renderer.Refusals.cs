// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.Render;

// What the renderer refuses and why: the settings it is created with, the sizes it will not make a target or
// a texture at, and the pass and frame a drawing call needs. Every refusal names what was wrong, and a
// refused size is logged so an agent reading the log sees it without a window.
public sealed unsafe partial class Renderer
{
    private static void CheckTheSettings(RendererSettings settings)
    {
        if (settings.FramesInFlight is < RendererSettings.FewestFramesInFlight
            or > RendererSettings.MostFramesInFlight)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.FramesInFlight,
                $"A renderer runs between {RendererSettings.FewestFramesInFlight} and "
                + $"{RendererSettings.MostFramesInFlight} frames in flight, the range SDL allows.");
        }

        if (settings.SpritesPerFrame < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.SpritesPerFrame,
                "A renderer draws at least one sprite a frame.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(settings.MeshInstancesPerFrame, nameof(settings));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.MeshInstancesPerFrame, int.MaxValue / sizeof(MeshInstance), nameof(settings));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(settings.LineSegmentsPerFrame, nameof(settings));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.LineSegmentsPerFrame, int.MaxValue / LineInstance.Bytes, nameof(settings));
        var bytesOfTheLongestRow = SizeEveryBackendGuarantees * OffscreenTarget.BytesPerPixel;
        if (settings.UploadBytesPerFrame < bytesOfTheLongestRow)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.UploadBytesPerFrame,
                $"A frame carries at least one row of the largest texture this renderer allows, which is {bytesOfTheLongestRow} bytes.");
        }
    }

    // A line has to have a segment to draw and a width to draw it at, and every number in it has to be one
    // the camera can map: a point that is not finite would reach the GPU as a quad of no position at all.
    private static void CheckTheLine(ReadOnlySpan<Vector2> points, float width)
    {
        if (points.Length < 2)
        {
            throw new ArgumentException(
                $"A line is drawn through at least two points, one segment; this one has {points.Length}.",
                nameof(points));
        }

        if (width <= 0 || !float.IsFinite(width))
        {
            throw new ArgumentOutOfRangeException(
                nameof(width), width, "A line's width is a finite number of world units above 0.");
        }

        for (var point = 0; point < points.Length; point++)
        {
            if (!float.IsFinite(points[point].X) || !float.IsFinite(points[point].Y))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(points),
                    points[point],
                    $"A line's points are world points of two finite numbers; point {point} is not.");
            }
        }
    }

    // Every target or texture the renderer refuses, with the size asked for and the limit, so an agent sees why.
    [LogMessage(
        LogLevel.Error,
        "Refused a {What} of {Width} by {Height} pixels: this renderer's limit is {MaxTargetSize} pixels on a side")]
    private static partial void SizeRefused(
        JsonLinesLogger logger, string what, long width, long height, long maxTargetSize);

    private void ThrowIfOverTheLimit(string what, int width, int height)
    {
        if (width >= 1 && height >= 1 && width <= MaxTargetSize && height <= MaxTargetSize)
        {
            return;
        }

        SizeRefused(_logger, what, width, height, MaxTargetSize);
        var message = width < 1 || height < 1
            ? $"A {what} of {width} by {height} pixels is not a size: every side must be at least 1 and at most this renderer's limit of {MaxTargetSize} pixels."
            : $"A {what} of {width} by {height} pixels is over this renderer's limit of {MaxTargetSize} pixels on a side.";
        throw new ArgumentOutOfRangeException(
            width < 1 || width > MaxTargetSize ? nameof(width) : nameof(height), message);
    }

    private static void ThrowIfThePassDrawsNothing(RenderPass pass)
    {
        if (pass is < RenderPass.Scene or > RenderPass.Ui)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pass),
                pass,
                $"The {nameof(RenderPass.Scene)}, {nameof(RenderPass.Overlays)} and {nameof(RenderPass.Ui)} passes draw sprites; the {nameof(RenderPass.Shadows)} pass draws shadow casters, of which there are none yet, so it takes neither a camera nor a sprite.");
        }
    }

    private OffscreenTarget ThrowIfNoFrameIsRunning() =>
        _target ?? throw new InvalidOperationException("No frame is running: begin one before drawing or ending it.");
}
