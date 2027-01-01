// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Mercator.Core;
using Mercator.Host;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

[NonParallelizable]
[Category("Slow")]
public class MeshReplacementTimingTests
{
    private const int FramesPerSecond = 180;
    private const int ChangesPerSecond = 30;
    private const int Frames = FramesPerSecond * 4;
    private const int UploadBytes = 16 * 1024 * 1024;
    private static readonly Rgba White = new(255, 255, 255, 255);

    [Test]
    public void ReplaceDuringFrames_ReportsWhereTheFrameSpentItsTime(
        [Values(0, 1, 34_000, 625_000)] int triangles, [Values(0, 2)] int workers)
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 1, UploadBytes), log);
        using var target = renderer.CreateOffscreenTarget(2560, 1440);
        var columns = triangles switch { 625_000 => 625, 34_000 => 170, _ => 1 };
        var rows = Math.Max(1, triangles / 2 / columns);
        var points = new Vector3[triangles <= 1 ? 3 : (columns + 1) * (rows + 1)];
        var normals = new Vector3[points.Length];
        var uv = new Vector2[points.Length];
        var indices = new uint[Math.Max(1, triangles) * 3];
        MakeGrid(points, indices, columns, rows);
        using var mesh = renderer.CreateMesh(points.Length, indices.Length);
        var trace = new Trace();
        var cpu = new ThreadProcessorTime();
        var frames = new Sample[Frames];
        Task preparation = Task.CompletedTask;
        Change();
        Finish();
        var warming = Stopwatch.GetTimestamp();
        for (var warm = 0; warm < 30 && Stopwatch.GetElapsedTime(warming) < TimeSpan.FromSeconds(1); warm++)
        {
            Draw();
        }

        renderer.WaitForSubmittedFrames();
        using var busy = new CancellationTokenSource();
        var threads = Enumerable.Range(0, workers).Select(_ => new Thread(() =>
        {
            while (!busy.IsCancellationRequested)
            {
                Thread.SpinWait(1024);
            }
        })).ToArray();
        foreach (var thread in threads)
        {
            thread.Start();
        }

        renderer.MeshTiming = trace.Record;
        var changes = 0;
        var measured = 0;
        var start = Stopwatch.GetTimestamp();
        var next = start;
        try
        {
            for (var i = 0; i < Frames; i++)
            {
                while (Stopwatch.GetTimestamp() < start + i * Stopwatch.Frequency / FramesPerSecond)
                {
                    Thread.SpinWait(32);
                }

                var paused = GC.GetTotalPauseDuration();
                cpu.StartOfTheFrame();
                var begun = Stopwatch.GetTimestamp();
                if (triangles > 0 && begun >= next && !mesh.IsPending)
                {
                    preparation.GetAwaiter().GetResult();
                    Change();
                    changes++;
                    next = start + changes * Stopwatch.Frequency / ChangesPerSecond;
                }

                var requested = Stopwatch.GetTimestamp();
                var report = Draw();
                frames[i] = new(begun, Stopwatch.GetTimestamp(), report.SpentInsideTheSubmission,
                    report.WaitedForAFrameInFlight, trace.Gates, trace.Recording, trace.Retirement,
                    trace.SinceRetirement, GC.GetTotalPauseDuration() - paused, requested - begun,
                    trace.Queued - requested, trace.Submitted, cpu.SinceTheStartOfTheFrame());
                trace.Gates = trace.Recording = trace.Retirement = 0;
                measured++;
                if (Stopwatch.GetElapsedTime(start) >= TimeSpan.FromSeconds(5))
                {
                    break;
                }
            }
        }
        finally
        {
            busy.Cancel();
            foreach (var thread in threads)
            {
                thread.Join();
            }

            Finish();
        }

        trace.Report(frames[..measured], changes, app);
        Assert.That(changes, triangles == 0 ? Is.Zero : Is.Positive);

        void Change() => preparation = mesh.UpdateAsync(points, normals, uv, indices);

        FrameReport Draw()
        {
            renderer.BeginFrame(target, default, 1);
            renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 720));
            renderer.DrawMesh(mesh, new MeshMaterial(White), Matrix4x4.Identity, White);
            return renderer.EndFrame();
        }

        void Finish()
        {
            preparation.GetAwaiter().GetResult();
            renderer.WaitForSubmittedFrames();
            while (mesh.IsPending)
            {
                Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(10)), Is.True);
                Draw();
                renderer.WaitForSubmittedFrames();
            }
        }
    }

    private static void MakeGrid(Vector3[] points, uint[] indices, int columns, int rows)
    {
        var stride = columns + 1;
        for (var i = 0; i < points.Length; i++)
        {
            points[i] = new Vector3(2f * (i % stride) / columns - 1, 2f * (i / stride) / rows - 1, 0);
        }

        int[] corners = [0, 1, stride, stride, 1, stride + 1];
        for (var i = 0; i < indices.Length; i++)
        {
            var cell = i / corners.Length;
            indices[i] = (uint)(cell + cell / columns + corners[i % corners.Length]);
        }
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Sample(long Start, long End, TimeSpan Submit, TimeSpan Fence,
        long Gates, long Recording, long Retirement, bool SinceRetirement, TimeSpan Pause,
        long Request, long Queue, long Submitted, TimeSpan? Cpu)
    {
        internal double Milliseconds => Ms(End - Start);
    }

    private static double Ms(long ticks) => ticks * 1000d / Stopwatch.Frequency;

    private sealed class Trace
    {
        private readonly List<(long Start, long End)> _creation = new(Frames * 2);
        private readonly List<(long Start, long End)> _packing = new(Frames);
        private readonly List<(long Start, long End)> _staging = new(Frames * 2);
        internal long Gates;
        internal long Recording;
        internal long Retirement;
        internal long Queued;
        internal long Submitted;
        internal bool SinceRetirement;
        private bool _retired;

        internal void Record(MeshPhase phase, long start, long end)
        {
            switch (phase)
            {
                case MeshPhase.Create: _creation.Add((start, end)); break;
                case MeshPhase.Pack: _packing.Add((start, end)); break;
                case MeshPhase.Stage: _staging.Add((start, end)); break;
                case MeshPhase.Gate: Gates += end - start; break;
                case MeshPhase.Submit: Submitted = end; break;
                case MeshPhase.Retire:
                    Retirement += end - start;
                    _retired = true;
                    break;
                case MeshPhase.Record:
                    Queued = start;
                    Recording += end - start;
                    SinceRetirement = _retired;
                    _retired = false;
                    break;
            }
        }

        internal void Report(Sample[] frames, int changes, App app)
        {
            var sorted = frames.OrderBy(f => f.Milliseconds).ToArray();
            var worst = sorted[^1];
            var numbers = new FrameNumbers(Stopwatch.GetElapsedTime(worst.Start, worst.End), worst.Fence,
                TimeSpan.Zero, worst.Pause, worst.Cpu);
            var record = Ms(worst.Submitted - worst.Start - worst.Request - worst.Queue) - worst.Submit.TotalMilliseconds;
            TestContext.Out.WriteLine($"{app.GpuBackend} {app.GpuDevice} {changes} changes in {Ms(frames[^1].End - frames[0].Start):F0} ms, " +
                $"{_creation.Count} buffers, {frames.Length} frames. Frame ms median {sorted[frames.Length / 2].Milliseconds:F3} " +
                $"p99 {sorted[frames.Length * 99 / 100].Milliseconds:F3} max {worst.Milliseconds:F3}");
            TestContext.Out.WriteLine($"Worst ms request {Ms(worst.Request):F3} begin and queue {Ms(worst.Queue):F3} record {record:F3} " +
                $"submit {worst.Submit.TotalMilliseconds:F3} after submit {Ms(worst.End - worst.Submitted):F3}");
            TestContext.Out.WriteLine($"Within it ms fence {worst.Fence.TotalMilliseconds:F3} locks {Ms(worst.Gates):F3} " +
                $"record uploads {Ms(worst.Recording):F3} retire {Ms(worst.Retirement):F3} GC pause {worst.Pause.TotalMilliseconds:F3}");
            if (worst.Cpu is { } cpu)
            {
                TestContext.Out.WriteLine($"Frame thread CPU ms during worst {cpu.TotalMilliseconds:F3}");
            }

            TestContext.Out.WriteLine($"Worst at 144 Hz {numbers.WhyItWasLate(TimeSpan.FromSeconds(1d / 144))}");
            TestContext.Out.WriteLine($"Submit mean ms after retirement {MeanSubmit(true):F3} other {MeanSubmit(false):F3}, " +
                $"worst after retirement {worst.SinceRetirement}, total GC pause {frames.Sum(f => f.Pause.TotalMilliseconds):F3}");
            Worker("create", _creation);
            Worker("pack", _packing);
            Worker("stage", _staging);

            double MeanSubmit(bool retired) => frames.Where(f => f.SinceRetirement == retired)
                .Select(f => f.Submit.TotalMilliseconds).DefaultIfEmpty().Average();

            void Worker(string name, List<(long Start, long End)> spans)
            {
                var overlap = spans.Sum(s => Math.Max(0, Math.Min(worst.End, s.End) - Math.Max(worst.Start, s.Start)));
                TestContext.Out.WriteLine($"{name} ms overlapping worst {Ms(overlap):F3} max {Ms(spans.Select(s => s.End - s.Start).DefaultIfEmpty().Max()):F3}");
            }
        }
    }
}
