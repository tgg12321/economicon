// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

[NonParallelizable]
[Category("Slow")]
public class SceneSampleTimingTests
{
    private const int Warmup = 24;
    private const int Frames = 100;
    private const int Rounds = 5;
    private static readonly int[] Requested = [1, 2, 4, 8];

    [TestCase(false)]
    [TestCase(true)]
    public void CompletedFrames_At1920By1200_ReportMedianIntervals(bool bright)
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var stage = new BrightStage(app, log);
        using var target = stage.Renderer.CreateOffscreenTarget(1920, 1200);
        var counts = Requested.Select(count => CountInUse(stage.Renderer, count)).Distinct().ToArray();
        var times = counts.Select(_ => new List<double>()).ToArray();
        for (var round = 0; round < Rounds; round++)
        {
            for (var i = 0; i < counts.Length; i++)
            {
                var at = (i + round) % counts.Length;
                stage.Renderer.SetSamplesPerPixel(counts[at]);
                Measure(stage, target, bright, times[at]);
            }
        }

        TestContext.Out.WriteLine($"{app.GpuBackend} {app.GpuDevice}, 1920x1200, bright={bright}");
        for (var i = 0; i < counts.Length; i++)
        {
            Assert.That(times[i], Has.Count.EqualTo(Frames * Rounds));
            times[i].Sort();
            var median = times[i][times[i].Count / 2];
            TestContext.Out.WriteLine($"{counts[i]} samples, {median:F3} ms");
            Assert.That(median, Is.Positive);
        }
    }

    private static int CountInUse(Renderer renderer, int requested)
    {
        renderer.SetSamplesPerPixel(requested);
        return renderer.SamplesPerPixel;
    }

    private static void Measure(BrightStage stage, OffscreenTarget target, bool bright, List<double> times)
    {
        var renderer = stage.Renderer;
        renderer.WaitForSubmittedFrames();
        long last = 0;
        for (var frame = 0; frame < Warmup + Frames; frame++)
        {
            stage.Begin(target, BrightStage.Dark);
            if (bright)
            {
                renderer.UseBrightScene(BrightStage.Look);
            }

            stage.Glowing(new PixelBlock(0, 0, target.Width, target.Height), new Rgba(90, 60, 40, 255), 1);
            stage.Glowing(new PixelBlock(640 + frame, 400, 300, 200), BrightStage.White, 8);
            var report = renderer.EndFrame();
            if (frame == Warmup - 1)
            {
                last = report.SubmittedFrame;
            }

            if (frame >= Warmup)
            {
                Collect(report.CompletedFrame);
                if (frame == Warmup + Frames - 1)
                {
                    renderer.WaitForSubmittedFrames();
                    Collect(report.CompletedFrame);
                }
            }
        }

        void Collect(long through)
        {
            while (last < through)
            {
                times.Add(renderer.CompletedFrameTime(++last).TotalMilliseconds);
            }
        }
    }
}
