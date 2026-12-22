// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleScene.Presentation;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    /// <summary>
    /// The scene answers a press in the first frame begun after the event is pumped and in no other. The
    /// proof is the picture: injecting before the frame starts puts the marker in that frame, and injecting
    /// from inside a frame, after its pump, leaves that frame unmarked and marks the one after it. Both the
    /// key and the mouse button come from binding defs the sample's own packs ship.
    /// </summary>
    [Test]
    public void SampleSceneInput_InjectedOnEitherSideOfThePump_MarksTheFirstFrameBegunAfterItIsPumped(
        [Values] bool click)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(SampleScenePacks);
        Assert.That(packs.Errors, Is.Empty);
        using var host = new GameHost(
            log,
            new RendererSettings(2, FiguresTheTickTestsPublish + SceneView.MostMarkers, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            32,
            art: new PackArt(packs.Lookup).Open);
        var view = new SceneView(
            FiguresTheTickTestsPublish,
            PublicationHandover<PublishedSceneFigure>.MinimumBufferCount,
            TheSampleLook(packs, log, host.Bindings));

        // Drawn before the scene is, so the injection it carries lands after this frame's pump and before
        // the frame that would answer it has drawn anything.
        Action? afterPump = null;
        host.OpenView(new NamespacedId("test:after-pump"), _ =>
        {
            afterPump?.Invoke();
            afterPump = null;
        });
        view.Open(host, () => { }, () => { });

        // One figure in the left columns and one off the right edge, so every row and column a marker takes
        // holds the background and nothing else.
        Publish(view.Handover, tick: 0, east: 0, north: 0, tint: 1);
        Assert.That(DrawUntilUploaded(host, sprites: FiguresTheTickTestsPublish, ground: FiguresTheTickTestsPublish).TexturesFailed, Is.Zero);

        // A button event carries no position of its own, on real hardware or injected: the pointer is moved
        // to where the clicks will land, once, and stays there.
        host.Injection.MoveMouse(ClickX, ClickY, ClickX, ClickY);

        Press(host, click);
        MarkedPicture(host, click, marked: true);

        Release(host, click);
        MarkedPicture(host, click, marked: false);

        afterPump = () => Press(host, click);
        MarkedPicture(host, click, marked: false);
        MarkedPicture(host, click, marked: true);
    }

    /// <summary>Where the pointer is put when a click is injected, clear of the figures and the tick.</summary>
    private static int ClickX => 20;

    private static int ClickY => 24;

    private static void Press(GameHost host, bool click)
    {
        if (click)
        {
            host.Injection.PressMouseButton(MouseButton.Left, ClickX, ClickY);
        }
        else
        {
            host.Injection.PressKey(Key.Space);
        }
    }

    private static void Release(GameHost host, bool click)
    {
        if (click)
        {
            host.Injection.ReleaseMouseButton(MouseButton.Left, ClickX, ClickY);
        }
        else
        {
            host.Injection.ReleaseKey(Key.Space);
        }
    }

    /// <summary>
    /// Draws one frame, waits for the GPU to finish it, and holds the marker's own pixel and the report
    /// beside it to the same answer: a marked frame pumped the press, answered it and timed the answer.
    /// </summary>
    private static void MarkedPicture(GameHost host, bool click, bool marked)
    {
        var next = host.Report.HostFrame + 1;
        var render = host.NextFrame(SampleSceneBackground);
        host.WaitForFrame();
        Assert.That(render.SubmittedFrame, Is.EqualTo(next));
        Assert.That(render.CompletedFrame, Is.EqualTo(next), "the frame the marker is read from finished on the GPU");
        Assert.That(host.Report.ResponseLatency.HasValue, Is.EqualTo(marked));

        var pixels = Pixels(host);
        var centre = click ? (X: ClickX, Y: ClickY) : (X: 32 - (SceneView.MarkerPixels / 2), Y: SceneView.MarkerPixels / 2);
        var colour = click ? SceneView.PointMarkerColour : SceneView.PressMarkerColour;
        Assert.That(
            PixelAt(pixels, centre.X, centre.Y),
            Is.EqualTo(marked ? colour : SampleSceneBackground),
            "the marker of the press this frame owns");

        using var document = JsonDocument.Parse(host.Report.ToJson());
        var root = document.RootElement;
        var expected = marked ? next.ToString(CultureInfo.InvariantCulture) : "null";
        Assert.That(root.GetProperty("hostFrame").GetInt64(), Is.EqualTo(next));
        Assert.That(root.GetProperty("pumpedFrame").GetRawText(), Is.EqualTo(expected));
        Assert.That(root.GetProperty("responseFrame").GetRawText(), Is.EqualTo(expected));
    }
}
