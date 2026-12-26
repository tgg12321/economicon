// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;

namespace Economicon.Cli;

/// <summary>
/// The pictures a served world can be asked for: one of the presentation views handed in with it, drawn on
/// its own, offscreen, at the size the client asked for. A serve has no window and no frame loop, so the
/// only frame it ever draws is the one a request asks for, and a world handed no views has no screenshot
/// method at all - nothing here is reached and no graphics library is loaded (T7, criterion 2).
/// </summary>
internal sealed partial class ServedWorld
{
    // One frame in flight: a picture is drawn and waited for inside the request that asked for it, so there
    // is never a second frame to overlap it with. The sprite and upload capacities are the engine's own
    // defaults, so a view drawn for a client is held to the same per-frame limits as one drawn in a window.
    private static readonly RendererSettings ForOnePictureAtATime = new(
        1, RendererSettings.DefaultSpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame);

    // What a view's picture starts as behind it: opaque black, so a view that paints nowhere is a black
    // picture rather than one whose pixels depend on what the GPU last left there.
    private static readonly Rgba BehindTheView = new(0, 0, 0, 255);

    // Every picture is drawn into a target made for the size it was asked for, never into one of the host's
    // own, so the host is built at the smallest size a renderer will make (Renderer.CreateOffscreenTarget).
    private const int NoPictureOfItsOwn = 1;

    private readonly OpenViews[] _views;

    // Built on the first request for a picture and kept for the rest of the serve, because a GPU device
    // costs about a quarter of a second to make and the views opened on it are opened once.
    private GameHost? _host;

    // Why this machine cannot render, once it has turned out that it cannot, which ends the serve
    // (see TheHostShowingTheWorld).
    private string? _cannotRender;

    // Views draw from what the world has published, between ticks, leaving its state and its hashes
    // untouched: a picture is a reading of the world, as a field image is (.claude/rules/visibility.md).
    private void Screenshot(in ControlRequest request, Utf8JsonWriter result)
    {
        // A serve draws one frame per request and has no window, so nothing here is holding a key: a press
        // is refused by name rather than ignored, which would leave a picture reading as an answered input.
        if (ControlArguments.Carries(request, ScreenshotArguments.ActionToPress))
        {
            throw new InvalidOperationException(
                $"a served world has no window and no input, so it answers no '{ScreenshotArguments.ActionToPress.Name}'; "
                    + "a game host under its own control serve does.");
        }

        var view = new NamespacedId(ControlArguments.Text(request, ScreenshotArguments.ViewToPicture));
        var width = PixelsOnASide(request, ScreenshotArguments.PictureWidth, view);
        var height = PixelsOnASide(request, ScreenshotArguments.PictureHeight, view);
        var host = TheHostShowingTheWorld();
        var file = RunFiles.ScreenshotOf(view, _run.TicksRun, ++_filesWritten);
        var path = _run.Folder.PathOf(file);
        long frame;
        long? shownTick;
        try
        {
            TakeThePicture(host, view, width, height, path, out frame, out shownTick);
        }
        catch (ArgumentException cannot)
        {
            throw TheRefusalIn(cannot);
        }

        result.WriteStartObject();
        result.WriteNumber("tick"u8, _run.TicksRun);
        result.WriteString("view"u8, view.ToString());
        if (shownTick is { } published)
        {
            result.WriteNumber("shownTick"u8, published);
        }
        else
        {
            result.WriteNull("shownTick"u8);
        }

        result.WriteNumber("frame"u8, frame);
        result.WriteString("path"u8, path);
        result.WriteNumber("width"u8, width);
        result.WriteNumber("height"u8, height);

        // Read from the file itself, so an answer only says a picture is there once it is complete, as the
        // same method on a game host does (HostControl).
        result.WriteNumber("bytes"u8, new FileInfo(path).Length);
        result.WriteEndObject();
    }

    // A view makes its textures in its own first draw, and their pixels reach the GPU over the frames after
    // that, so a frame handed a texture still on its way skips the sprite rather than waiting for it
    // (Economicon.Render, IRenderer). A serve draws no other frames, so its first picture of a view would be
    // the clear colour alone; it is not a frame itself, though, so it can draw the picture again, and each
    // attempt carries the upload further along. Bounded, because a view asking for more pixels than a frame's
    // upload budget carries would otherwise keep a client waiting with no word.
    private const int PicturesOfAViewBeforeGivingUp = 8;

    // Taken again while the picture is missing sprites the view asked for, so a client is never told a
    // picture is ready while part of what the view drew is absent from it (T7, criterion 4).
    private static void TakeThePicture(
        GameHost host, NamespacedId view, int width, int height, string path, out long frame,
        out long? shownTick)
    {
        var taken = 0;
        do
        {
            if (!host.TryCaptureView(view, width, height, BehindTheView, path, _ => { }, out frame, out shownTick))
            {
                throw new InvalidOperationException(
                    "a picture this serve began is still being written; ask again once it is.");
            }

            // The capture writes the file on its own thread, and a serve has no frames to wait behind:
            // without this the answer would name a file still being written, or not there at all.
            host.WaitForEveryPicture();
            taken++;
        }
        while (host.SpritesTheLastViewPictureSkipped > 0 && taken < PicturesOfAViewBeforeGivingUp);

        if (host.SpritesTheLastViewPictureSkipped > 0)
        {
            var left = host.SpritesTheLastViewPictureSkipped;
            throw new InvalidOperationException(FormattableString.Invariant(
                $"view '{view}' left {left} sprites out of its picture in {taken} tries: more pixels than that many frames carry to the GPU."));
        }
    }

    // The renderer refuses a side it cannot make a target for, and that refusal names the pixels asked for;
    // this one is for the sizes no renderer could be asked about, which would not survive the narrowing.
    private static int PixelsOnASide(in ControlRequest request, ConsoleArgument side, NamespacedId view)
    {
        var pixels = ControlArguments.WholeNumber(request, side);
        return pixels is > 0 and <= int.MaxValue
            ? (int)pixels
            : throw new InvalidOperationException(FormattableString.Invariant(
                $"no picture of view '{view}' is {pixels} pixels on a side: a side is at least one pixel."));
    }

    private GameHost TheHostShowingTheWorld()
    {
        if (_host is { } already)
        {
            return already;
        }

        // Offscreen (no window title), on the thread the server runs every request on, which is the thread
        // the serve itself was started on and never the one accepting clients (T7, criterion 3).
        GameHost host;
        try
        {
            host = new GameHost(_run.Log, ForOnePictureAtATime, NoPictureOfItsOwn, NoPictureOfItsOwn);
        }
        catch (Exception cannotRender) when (cannotRender is PlatformException or DllNotFoundException)
        {
            // A machine with no graphics driver cannot grow one, and SDL may be started once in a process
            // (Economicon.Platform, App), so this serve will never draw anything: it says so to the client
            // that asked and then ends as a failed run, rather than refusing every later request the same
            // way while a client waits for a picture that can never come.
            _cannotRender = FormattableString.Invariant(
                $"this machine cannot render, so no picture of a view can be taken: {cannotRender.Message}");
            _server.Stop();
            throw new InvalidOperationException(_cannotRender, cannotRender);
        }

        foreach (var open in _views)
        {
            open(host, _run.World);
        }

        _host = host;
        return host;
    }
}
