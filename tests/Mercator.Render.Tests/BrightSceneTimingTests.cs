// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

/// <summary>What a bright scene adds to the graphics card's own time, beside the same frame without one.</summary>
[NonParallelizable]
[Category("Slow")]
public class BrightSceneTimingTests
{
    private const int FramesARun = 60;
    private const int Rounds = 8;
    private const int SettlingFrames = 12;
    private const int MostLayers = 1024;

    private static readonly (string Name, BrightScene? Look)[] Ways =
    [
        ("ordinary", null),
        ("tone curve alone", BrightStage.Look with { BloomStrength = 0 }),
        ("coarse bloom", BrightStage.Look with { CoarseBloom = true }),
        ("bloom", BrightStage.Look),
    ];

    [TestCase(1600, 900)]
    [TestCase(2560, 1440)]
    public void BrightFrames_BesideOrdinaryOnes_ReportWhatTheyCostTheGraphicsCard(int width, int height)
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var stage = new BrightStage(app, log, sprites: MostLayers);
        using var target = stage.Renderer.CreateOffscreenTarget(width, height);
        var times = Ways.Select(_ => new List<double>()).ToArray();
        var firstBright = Stopwatch.GetTimestamp();
        Draw(stage, target, BrightStage.Look, layers: 1);
        var made = Stopwatch.GetElapsedTime(firstBright);
        var layers = LayersThatKeepTheCardBusy(stage, target);

        for (var round = 0; round < Rounds; round++)
        {
            for (var way = 0; way < Ways.Length; way++)
            {
                Time(stage, target, Ways[way].Look, layers, times[way]);
            }
        }

        var medians = times.Select(Median).ToArray();
        TestContext.Out.WriteLine(
            $"{app.GpuBackend} {app.GpuDevice} {width}x{height}, {layers} layers, first bright frame {made.TotalMilliseconds:F1} ms");
        for (var way = 0; way < Ways.Length; way++)
        {
            TestContext.Out.WriteLine(
                $"{Ways[way].Name}: median {medians[way]:F3} ms, added {medians[way] - medians[0]:F3} ms");
        }

        Assert.That(medians, Has.All.Positive);
    }

    // The interval between two finished frames is the card's own time only while the card is what they wait for.
    private static int LayersThatKeepTheCardBusy(BrightStage stage, OffscreenTarget target)
    {
        const double BusyMilliseconds = 2;
        var layers = 8;
        while (layers < MostLayers)
        {
            var times = new List<double>();
            Time(stage, target, look: null, layers, times);
            if (Median(times) >= BusyMilliseconds)
            {
                break;
            }

            layers *= 2;
        }

        return layers;
    }

    private static void Time(
        BrightStage stage, OffscreenTarget target, BrightScene? look, int layers, List<double> milliseconds)
    {
        for (var frame = 0; frame < FramesARun; frame++)
        {
            var report = Draw(stage, target, look, layers);
            if (frame >= SettlingFrames)
            {
                milliseconds.Add(report.FrameTime.TotalMilliseconds);
            }
        }
    }

    private static FrameReport Draw(BrightStage stage, OffscreenTarget target, BrightScene? look, int layers)
    {
        stage.Begin(target, BrightStage.Dark);
        if (look is { } given)
        {
            stage.Renderer.UseBrightScene(given);
        }

        stage.Glowing(new PixelBlock(0, 0, target.Width, target.Height), new Rgba(90, 60, 40, 255), 1);
        stage.Glowing(new PixelBlock(target.Width / 3, target.Height / 3, 300, 200), BrightStage.White, 8);
        for (var layer = 0; layer < layers; layer++)
        {
            stage.Renderer.DrawRectangle(
                RenderPass.Overlays, Vector2.Zero, new Vector2(target.Width, target.Height), new Rgba(1, 1, 1, 2));
        }

        return stage.Renderer.EndFrame();
    }

    private static double Median(List<double> times)
    {
        times.Sort();
        return times[times.Count / 2];
    }
}
