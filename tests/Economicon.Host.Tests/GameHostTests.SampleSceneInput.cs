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
using SampleBasePack;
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

    /// <summary>
    /// A press of the scene's bound key answers in the picture and reaches the sim, at every speed the host
    /// runs at and while it is paused. The press is injected from inside a frame, after that frame's pump
    /// and while a tick the test's own clock started is still running: the frame begun after it carries the
    /// marker, holding the key gives no second order, and the colour the order asks for is absent from every
    /// picture before the tick the session returned and in the first one that takes it.
    /// </summary>
    [Test]
    public void SampleSceneRecolour_HeldAtAnySpeed_MarksOneFrameAndRecoloursFromTheTargetTick(
        [Values(0, 10, 20, 40)] int rate)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(rate == 0);
        using var packs = PackSet.Open(SampleScenePacks);
        Assert.That(packs.Errors, Is.Empty);
        using var host = new GameHost(
            log,
            new RendererSettings(2, OneFigure + SceneView.MostMarkers, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            32,
            art: new PackArt(packs.Lookup).Open);
        var view = new SceneView(
            OneFigure,
            PublicationHandover<PublishedSceneFigure>.MinimumBufferCount,
            TheSampleLook(packs, log, host.Bindings));
        var probe = new Probe(entered, release) { HoldFrom = 1 };
        var gate = new Gate { Hold = false };
        var clock = new Clock();

        // Drawn before the scene is, so a press it carries lands after this frame's pump.
        Action? afterPump = null;
        host.OpenView(new NamespacedId("test:after-pump"), _ =>
        {
            afterPump?.Invoke();
            afterPump = null;
        });
        probe.Connect = world => view.Open(host, world);
        host.StartSimulation(
            1,
            1,
            SceneRecolour.ByteCount,
            jobs => Build(
                log, metrics, jobs, gate, probe, new SampleSceneModule(OneFigure, SampleSceneModule.DefaultTints),
                command: SampleSceneModule.Recolour),
            clock,
            playerSlot: 1);
        SceneView.MapTheRecolour(host.Commands);
        var interval = rate == 0 ? 50 : 1000 / rate;
        host.QueueSpeed(rate == 0 ? 20 : rate);
        Applied(host, rate == 0 ? 20 : rate, 0);
        clock.Add(interval);
        clock.Settle();
        try
        {
            if (rate == 0)
            {
                host.QueueSpeed(0);
                Applied(host, 0, 1);
            }
            else
            {
                // The second interval starts the tick the press will land inside, which the sim holds until
                // this test lets go of it.
                clock.Add(interval);
                Assert.That(entered.Wait(60_000), Is.True, "the tick the press lands inside is running");
            }

            Assert.That(
                DrawUntilUploaded(host, sprites: OneFigure, ground: OneFigure).TexturesFailed,
                Is.Zero,
                "the figure's picture and its patch of ground reached the GPU");

            afterPump = () => host.Injection.PressKey(Key.Space);
            ScenePicture(host, tick: 0, marked: false, tint: 0);
            ScenePicture(host, tick: 0, marked: true, tint: 0);

            // Held, not pressed again: the marker goes and no further order is given.
            ScenePicture(host, tick: 0, marked: false, tint: 0);
            ScenePicture(host, tick: 0, marked: false, tint: 0);
            host.Injection.ReleaseKey(Key.Space);
            ScenePicture(host, tick: 0, marked: false, tint: 0);
        }
        finally
        {
            release.Set();
        }

        long target = -1;
        Assert.That(SpinWait.SpinUntil(() => host.TryReadTarget(out target), 60_000), Is.True, "Missing press receipt");
        Assert.That(gate.Orders, Is.EqualTo(1), "one order for all the frames the key was held");
        Assert.That(target, Is.EqualTo(rate == 0 ? 2 : 3));
        TestContext.Out.WriteLine($"Rate {rate}, target tick {target}");
        if (rate == 0)
        {
            host.QueueSpeed(20);
            Applied(host, 20, 1);
        }
        else
        {
            Assert.That(SpinWait.SpinUntil(() => host.Tick > 1, 60_000), Is.True, "the held tick finished");
            ScenePicture(host, tick: 1, marked: false, tint: 0);
        }

        while (host.Tick <= target)
        {
            var tick = host.Tick;
            clock.Add(interval);
            clock.Settle();
            Assert.That(host.Tick, Is.EqualTo(tick + 1));
            ScenePicture(host, tick, marked: false, tint: tick >= target ? SceneView.RecolourStep : 0);
        }

        Assert.That(gate.Orders, Is.EqualTo(1), "and no order the press did not give");
    }

    /// <summary>One figure is enough to read a tint back from, and it walks a path of its own.</summary>
    private static int OneFigure => 1;

    /// <summary>Where the key's marker is centred: the top right corner the scene puts it in.</summary>
    private static int PressMarkerX => 32 - (SceneView.MarkerPixels / 2);

    private static int PressMarkerY => SceneView.MarkerPixels / 2;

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
        var centre = click ? (X: ClickX, Y: ClickY) : (X: PressMarkerX, Y: PressMarkerY);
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

    /// <summary>
    /// Draws one frame of a running scene and holds the picture, the report and the session to one answer:
    /// the key's marker, the colour the figure of <paramref name="tick"/> was published in, and the tick
    /// that publication came from. The figure walks two pixels east and one north a tick, so where it
    /// stands is read from the tick and never from the view.
    /// </summary>
    private static void ScenePicture(GameHost host, long tick, bool marked, long tint)
    {
        var next = host.Report.HostFrame + 1;
        var render = host.NextFrame(SampleSceneBackground);
        host.WaitForFrame();
        Assert.That(render.SubmittedFrame, Is.EqualTo(next));
        Assert.That(render.CompletedFrame, Is.EqualTo(next), "the frame the colours are read from finished on the GPU");
        Assert.That(host.Report.ResponseLatency.HasValue, Is.EqualTo(marked));

        var pixels = Pixels(host);
        Assert.That(
            PixelAt(pixels, PressMarkerX, PressMarkerY),
            Is.EqualTo(marked ? SceneView.PressMarkerColour : SampleSceneBackground),
            "the marker of the press this frame owns");
        Assert.That(
            PixelAt(pixels, (int)((tick * 2) + 4), (int)(tick + 4)),
            Is.EqualTo(SceneView.ColourOf(tint)),
            "the figure in the colour the published tick holds");

        using var document = JsonDocument.Parse(host.Report.ToJson());
        var root = document.RootElement;
        var expected = marked ? next.ToString(CultureInfo.InvariantCulture) : "null";
        Assert.That(root.GetProperty("hostFrame").GetInt64(), Is.EqualTo(next));
        Assert.That(root.GetProperty("pumpedFrame").GetRawText(), Is.EqualTo(expected));
        Assert.That(root.GetProperty("responseFrame").GetRawText(), Is.EqualTo(expected));
        Assert.That(root.GetProperty("publicationTick").GetInt64(), Is.EqualTo(tick));
        Assert.That(
            root.GetProperty("publicationTicks").GetProperty("sample:scene").GetInt64(),
            Is.EqualTo(tick),
            "the scene's own view drew that tick");
    }
}
