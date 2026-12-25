// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Text.Json;
using Economicon.Content;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleBasePack;
using SampleScene.Presentation;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    /// <summary>
    /// The sample's packs with the data mod's two folders after them, which is the order the sample's own
    /// program loads for its modded run. The mod carries no code: the picture, the font, the colour and the
    /// key it changes all reach the scene through the same lookup and the same def load the base run uses.
    /// </summary>
    private static ImmutableArray<string> SampleSceneModdedPacks =>
    [
        .. SampleScenePacks,
        Path.Combine(AppContext.BaseDirectory, "samples", "SampleDataMod", "pack"),
        Path.Combine(AppContext.BaseDirectory, "samples", "SampleSceneModPack"),
        Path.Combine(AppContext.BaseDirectory, "samples", "SampleSoundModPack"),
    ];

    /// <summary>The colour the data mod patches onto the look pack's tile def, read back unchanged.</summary>
    private static Rgba SampleSceneModdedGround => new(200, 40, 90, 255);

    /// <summary>The border the mod's picture puts around the figure, where the base picture is all white.</summary>
    private static Rgba TheModsBorder => new(0, 0, 0, 255);

    /// <summary>
    /// The picture the figures are drawn from and the colour their ground is drawn in both come from the
    /// mod, through the file lookup and the def patch a modder would use. Nothing in the scene's code or in
    /// the frame knows the mod is there: the same view, the same material ID and the same art ID give a
    /// bordered figure over ground in the mod's colour.
    /// </summary>
    [Test]
    public void SampleSceneView_LoadedWithTheDataMod_DrawsTheModsPictureAndThePatchedGroundColour()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(SampleSceneModdedPacks);
        Assert.That(packs.Errors, Is.Empty);
        var view = new SceneView(figures: 2, PublicationHandover<PublishedSceneFigure>.MinimumBufferCount, TheSampleLook(packs, log));
        using var host = new GameHost(
            log,
            new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            32,
            art: new PackArt(packs.Lookup).Open);
        view.Open(host, () => { }, () => { });

        Publish(view.Handover, tick: 0, east: 0, north: 0, tint: 1);
        var report = DrawUntilUploaded(host, sprites: 2, ground: 2);
        var pixels = Pixels(host);

        Assert.That(report.TexturesFailed, Is.Zero, "the mod's picture was read and sent");
        Assert.That(PixelAt(pixels, 0, 0), Is.EqualTo(TheModsBorder), "the corner the base picture leaves white");
        Assert.That(
            PixelAt(pixels, SceneView.FigurePixels / 2, SceneView.FigurePixels / 2),
            Is.EqualTo(SceneView.ColourOf(1)),
            "and the middle the mod leaves white still takes the colour the figure published");
        Assert.That(
            PixelAt(pixels, 4, SceneView.FigurePixels + 4),
            Is.EqualTo(SampleSceneModdedGround),
            "the ground is drawn in the colour the mod patched onto the tile def");
    }

    /// <summary>
    /// The font the tick is written in comes from the mod: the face the scene's own font ID resolves to lays
    /// the digits out to a different width than the base pack's does, and the rows the digits ink in the
    /// picture are the rows that face gives them. A run that read the base font by mistake lays the digits
    /// out to the same width as the base pack and fails here.
    /// </summary>
    [Test]
    public void SampleSceneView_LoadedWithTheDataMod_WritesTheTickInTheFontTheModShips()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var basePacks = PackSet.Open(SampleScenePacks);
        using var packs = PackSet.Open(SampleSceneModdedPacks);
        Assert.That(packs.Errors, Is.Empty);
        var withoutTheMod = TheSampleLook(basePacks, log);
        var look = TheSampleLook(packs, log);
        var view = new SceneView(figures: 2, PublicationHandover<PublishedSceneFigure>.MinimumBufferCount, look);
        using var host = new GameHost(
            log,
            new RendererSettings(2, 2 + SceneView.MostTickCharacters, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            TallEnoughForTheTick,
            art: new PackArt(packs.Lookup).Open);
        view.Open(host, () => { }, () => { });

        Publish(view.Handover, tick: 7, east: 0, north: 0, tint: 1);
        var pixels = DrawUntilTheTickIsOnScreen(host, view);

        Assert.That(
            WidthOfTheWidestTick(look),
            Is.Not.EqualTo(WidthOfTheWidestTick(withoutTheMod)),
            "the face the scene's font ID resolves to is not the one the base pack ships");

        // A 7 has no part below the baseline, so the rows it covers are the rows the picture must hold.
        var seven = look.Face.MetricsOf(look.Face.GlyphFor('7'), SceneView.TickPixels);
        Assert.That(InkOfTheTick(pixels), Is.GreaterThan(0), "the digits of the tick are on screen");
        Assert.That(
            RowsTheTickInks(pixels),
            Is.EqualTo(seven.Height),
            "and every row the mod's font gives the digit was drawn");
    }

    /// <summary>
    /// The key the mod binds to the scene's recolour is the key the scene answers, and the key the base pack
    /// bound answers nothing: both go in through the same injection, and the one that is bound is followed
    /// from the marker in the frame that pumped it to the tick the session scheduled the order for and the
    /// colour that tick publishes.
    /// </summary>
    [Test]
    public void SampleSceneRecolour_LoadedWithTheDataMod_AnswersTheKeyTheModBindsAndNotTheOneItReplaced()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim(initialState: true);
        using var packs = PackSet.Open(SampleSceneModdedPacks);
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
        var probe = new Probe(entered, release);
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
        host.QueueSpeed(ModdedKeyRate);
        Applied(host, ModdedKeyRate, 0);
        clock.Add(ModdedKeyInterval);
        clock.Settle();
        Assert.That(
            DrawUntilUploaded(host, sprites: OneFigure, ground: OneFigure).TexturesFailed,
            Is.Zero,
            "the figure's picture and its patch of ground reached the GPU");

        // The key the base pack bound: pumped like any other press and answered by nothing, because no
        // loaded def names it any more.
        afterPump = () => host.Injection.PressKey(Key.Space);
        ScenePicture(host, tick: 0, marked: false, tint: 0);
        TheFrameThatPumpedAnUnboundKey(host);
        host.Injection.ReleaseKey(Key.Space);
        Assert.That(gate.Orders, Is.Zero, "the key the mod unbound submitted an order anyway");
        Assert.That(host.TryReadTarget(out _), Is.False, "and the session scheduled a tick for it");

        afterPump = () => host.Injection.PressKey(TheKeyTheModBinds);
        ScenePicture(host, tick: 0, marked: false, tint: 0);
        ScenePicture(host, tick: 0, marked: true, tint: 0);
        host.Injection.ReleaseKey(TheKeyTheModBinds);

        long target = -1;
        Assert.That(SpinWait.SpinUntil(() => host.TryReadTarget(out target), 60_000), Is.True, "Missing press receipt");
        Assert.That(gate.Orders, Is.EqualTo(1), "one order for the one key that is bound");
        Assert.That(target, Is.GreaterThan(host.Tick), "the order was scheduled for a tick still to come");
        TestContext.Out.WriteLine($"The mod's key recolours from tick {target}");

        while (host.Tick <= target)
        {
            var tick = host.Tick;
            clock.Add(ModdedKeyInterval);
            clock.Settle();
            Assert.That(host.Tick, Is.EqualTo(tick + 1));
            ScenePicture(host, tick, marked: false, tint: tick >= target ? SceneView.RecolourStep : 0);
        }

        Assert.That(gate.Orders, Is.EqualTo(1), "and no order the presses did not give");
    }

    /// <summary>The key the mod's binding def names in place of the one the base pack bound.</summary>
    private static Key TheKeyTheModBinds => Key.R;

    /// <summary>One speed is enough here: which key is bound is not a question of how fast the sim runs.</summary>
    private static int ModdedKeyRate => 20;

    private static int ModdedKeyInterval => 1000 / ModdedKeyRate;

    /// <summary>
    /// Draws the frame that pumps a press of a key no loaded binding def names. The host reports the pump,
    /// so the press did reach the frame, and nothing comes of it: no marker in the picture, no frame that
    /// answered it and no latency to time.
    /// </summary>
    private static void TheFrameThatPumpedAnUnboundKey(GameHost host)
    {
        var next = host.Report.HostFrame + 1;
        var render = host.NextFrame(SampleSceneBackground);
        host.WaitForFrame();
        Assert.That(render.CompletedFrame, Is.EqualTo(next), "the frame the corner is read from finished on the GPU");
        Assert.That(host.Report.ResponseLatency.HasValue, Is.False, "nothing was answered, so nothing was timed");
        Assert.That(
            PixelAt(Pixels(host), PressMarkerX, PressMarkerY),
            Is.EqualTo(SampleSceneBackground),
            "the corner a marker of an answered press would be drawn in");

        using var document = JsonDocument.Parse(host.Report.ToJson());
        var root = document.RootElement;
        Assert.That(root.GetProperty("pumpedFrame").GetInt64(), Is.EqualTo(next), "the press reached the frame");
        Assert.That(root.GetProperty("responseFrame").GetRawText(), Is.EqualTo("null"));
    }

    /// <summary>
    /// How wide the face lays out the widest tick the scene writes. Two fonts of the same size differ here
    /// unless they carry the same digit advances, which is what tells the mod's font from the base pack's.
    /// </summary>
    private static int WidthOfTheWidestTick(SceneLook look)
    {
        Span<LaidOutGlyph> glyphs = new LaidOutGlyph[SceneView.MostTickCharacters];
        return TextLayout.Of("1234567891", look.Face, SceneView.TickPixels, int.MaxValue, glyphs).Width;
    }
}
