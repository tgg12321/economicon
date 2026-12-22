// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleBasePack;
using SampleScene.Presentation;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    // Long enough that a loaded PC still gets the picture to the GPU, short enough that a run that never
    // will fails instead of hanging. The loop is bounded by the clock, not by a frame count.
    private static TimeSpan LongestUploadWait => TimeSpan.FromSeconds(10);

    /// <summary>
    /// What the scene looks like is read back from an offscreen target: one sprite per published figure,
    /// at the place the figure published, tinted by the colour it published. Publishing is done here rather
    /// than by a session so the tick a frame draws is exact.
    /// </summary>
    [Test]
    public void SampleSceneView_DrawsOneTintedSpritePerPublishedFigure_AndFollowsTheValuesItPublishes()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(SampleScenePacks);
        Assert.That(packs.Errors, Is.Empty);
        var view = new SceneView(figures: 2, PublicationHandover<PublishedSceneFigure>.MinimumBufferCount, TheSampleLook(packs));
        using var host = new GameHost(
            log,
            new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            32,
            art: new PackArt(packs.Lookup).Open);
        view.Open(host, () => { }, () => { });

        Publish(view.Handover, tick: 0, east: 0, north: 0, tint: 1);
        var first = DrawUntilUploaded(host, sprites: 2, ground: 2);
        Assert.That(first.TexturesFailed, Is.Zero);
        Assert.That(first.SpritesDrawn, Is.EqualTo(2), "both figures of the published tick were drawn");
        Assert.That(view.ShownTick, Is.Zero);
        var tinted = Pixels(host);

        Publish(view.Handover, tick: 1, east: 1, north: 1, tint: 2);
        host.NextFrame(SampleSceneBackground);
        Assert.That(view.ShownTick, Is.EqualTo(1));
        var moved = Pixels(host);

        // The first figure stands at the published place, in the published colour. Tint multiplies the
        // picture's white, so the pixel is the colour and not a blend of it.
        Assert.That(PixelAt(tinted, 0, 0), Is.EqualTo(SceneView.ColourOf(1)));
        Assert.That(PixelAt(moved, 0, 0), Is.EqualTo(SampleSceneBackground), "the figure walked out of the corner");
        Assert.That(
            PixelAt(moved, SceneView.FigurePixels, SceneView.FigurePixels),
            Is.EqualTo(SceneView.ColourOf(2)),
            "and stands a whole unit away, in the colour it published");
    }

    /// <summary>
    /// The ground the sample's figures stand on, drawn as generated geometry rather than a picture: one
    /// patch per figure, all of them one batch of the same mesh and the same material, and the colour comes
    /// from the pack that holds the scene's look and from nowhere in code.
    /// </summary>
    [Test]
    public void SampleSceneView_DrawsTheGroundUnderEveryFigureInOneBatch_AndFollowsTheValuesItPublishes()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var packs = PackSet.Open(SampleScenePacks);
        Assert.That(packs.Errors, Is.Empty);
        var view = new SceneView(figures: 2, PublicationHandover<PublishedSceneFigure>.MinimumBufferCount, TheSampleLook(packs));
        using var host = new GameHost(
            log,
            new RendererSettings(2, 2, RendererSettings.DefaultUploadBytesPerFrame),
            32,
            32,
            art: new PackArt(packs.Lookup).Open);
        view.Open(host, () => { }, () => { });

        Publish(view.Handover, tick: 0, east: 0, north: 0, tint: 1);
        var report = DrawUntilUploaded(host, sprites: 2, ground: 2);
        var standing = Pixels(host);

        Publish(view.Handover, tick: 1, east: 1, north: 0, tint: 2);
        host.NextFrame(SampleSceneBackground);
        var moved = Pixels(host);

        Assert.That(report.MeshInstancesSkipped, Is.Zero);
        Assert.That(report.MeshInstancesDrawn, Is.EqualTo(2), "one patch of ground per published figure");
        Assert.That(report.MeshDrawCalls, Is.EqualTo(1), "and all of them in one batch");

        // A whole unit below the figure's own cell, so neither covers the other and both can be read back.
        Assert.That(PixelAt(standing, 4, SceneView.FigurePixels + 4), Is.EqualTo(SampleSceneGround));
        Assert.That(PixelAt(standing, 4, 4), Is.EqualTo(SceneView.ColourOf(1)), "the figure stands over its ground");
        Assert.That(
            PixelAt(moved, 4, SceneView.FigurePixels + 4),
            Is.EqualTo(SampleSceneBackground),
            "the ground went east with the figure");
        Assert.That(PixelAt(moved, SceneView.FigurePixels + 4, SceneView.FigurePixels + 4), Is.EqualTo(SampleSceneGround));
    }

    private static Rgba SampleSceneBackground => new(12, 12, 12, 255);

    /// <summary>The colour the look pack's tile def declares, read back from the picture unchanged.</summary>
    private static Rgba SampleSceneGround => new(40, 90, 200, 255);

    /// <summary>The sample's own pack and the pack that holds its look, both shipped beside the binaries.</summary>
    private static ImmutableArray<string> SampleScenePacks =>
    [
        Path.Combine(AppContext.BaseDirectory, "samples", "SampleBasePack", "pack"),
        Path.Combine(AppContext.BaseDirectory, "samples", "SampleScenePack"),
    ];

    private static PackMaterials TheSampleLook(PackSet packs)
    {
        IModule[] modules = [new EngineDefsModule(), new SampleModule(), new SampleLookModule()];
        var look = new PackMaterials();
        var load = ContentLoad.Of(packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), look.Load);
        Assert.That(load.Ok, Is.True, string.Join(", ", load.Errors));
        return look;
    }

    private static void Publish(PublicationHandover<PublishedSceneFigure> handover, long tick, float east, float north, long tint)
    {
        var rows = handover.RowsToFill();
        rows[0] = new PublishedSceneFigure { Entity = EntityId.Parse("0#1"), East = east, North = north, Kind = 0, Tint = tint };
        rows[1] = new PublishedSceneFigure
        {
            Entity = EntityId.Parse("1#1"),
            East = east + SampleSceneModule.DefaultFigures,
            North = north,
            Kind = 1,
            Tint = tint,
        };
        handover.Publish(tick, rows.Length);
    }

    private static FrameReport DrawUntilUploaded(GameHost host, int sprites, int ground)
    {
        var waited = System.Diagnostics.Stopwatch.StartNew();
        FrameReport report;
        do
        {
            report = host.NextFrame(SampleSceneBackground);
        }
        while ((report.SpritesDrawn < sprites || report.MeshInstancesDrawn < ground)
            && report.TexturesFailed == 0
            && waited.Elapsed < LongestUploadWait);

        return report;
    }

    private static byte[] Pixels(GameHost host)
    {
        var (width, height) = host.Size;
        var pixels = new byte[width * height * 4];
        host.ReadPixels(pixels);
        return pixels;
    }

    private static Rgba PixelAt(byte[] pixels, int x, int y)
    {
        var at = ((y * 32) + x) * 4;
        return new Rgba(pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]);
    }
}
