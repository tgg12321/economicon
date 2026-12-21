// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Host;
using Economicon.Render;
using Microsoft.Extensions.Logging;

namespace Economicon.RenderSmoke;

internal static class HostSmoke
{
    public static int Run(bool visible)
    {
        using var log = new JsonLinesLog(Console.OpenStandardOutput(), 0, LogLevel.Information);
        var settings = new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 320, 180, "Economicon host check", visible, focusable: false);
        var frames = visible ? 45 : 1;
        if (!CheckPicture(host, new Rgba(32, 64, 128, 255), frames))
        {
            return ExitCode.CheckFailed;
        }

        if (visible)
        {
            var before = host.Size;
            host.Resize(640, 360);
            if (!CheckPicture(host, new Rgba(32, 160, 112, 255), frames) || host.Size == before)
            {
                return ExitCode.CheckFailed;
            }
        }

        using var marker = new InputMarker(host);
        return marker.CheckInput() ? ExitCode.Ok : ExitCode.CheckFailed;
    }

    private static bool CheckPicture(GameHost host, Rgba colour, int frames)
    {
        for (var i = 0; i < frames; i++)
        {
            host.NextFrame(colour);
        }

        var (width, height) = host.Size;
        var pixels = new byte[width * height * OffscreenTarget.BytesPerPixel];
        host.ReadPixels(pixels);
        var check = PixelCheck.OfOneColour(
            $"{width}x{height}", pixels, colour.Red, colour.Green, colour.Blue, colour.Alpha);
        Console.WriteLine(check);
        return check.Passed;
    }
}
