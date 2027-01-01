// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using NUnit.Framework;

namespace Mercator.Render.Tests;

public sealed partial class PackShaderTests
{
    private const int ManyMeshes = 10_000;

    [Test]
    [Category("Slow")]
    public void ThousandsOfPackMeshes_BesideEngineMeshes_ReportWhatTheyCostTheFrame()
    {
        using var packs = Open(Shader());
        using var stage = new PackStage(packs, 640, 360, ManyMeshes);
        var held = GC.GetTotalMemory(forceFullCollection: true);
        var (_, material) = Ready(stage, packs);
        TestContext.Out.WriteLine($"{stage.Backend} {stage.Device}, managed bytes the shaders hold: {GC.GetTotalMemory(true) - held}");
        var engine = Time("engine meshes", new MeshMaterial(Navy), values: null);
        var same = Time("pack meshes that share their values", material, values: null);
        var own = Time("pack meshes with values of their own", material, material.Parameters);
        Assert.That(new[] { engine, same, own }, Has.All.Zero, "bytes allocated in the frames");

        long Time(string what, MeshMaterial paint, ShaderParameters? values)
        {
            var queue = new List<double>();
            var record = new List<double>();
            var card = new List<double>();
            var allocated = 0L;
            var calls = 0;
            for (var frame = 0; frame < 240; frame++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                stage.Begin();
                var start = Stopwatch.GetTimestamp();
                for (var at = 0; at < ManyMeshes; at++)
                {
                    values?.SetNumber("power", at);
                    stage.Renderer.DrawMesh(
                        stage.Square, paint, Matrix4x4.CreateScale(0.005f)
                            * Matrix4x4.CreateTranslation((at % 100 * 0.02f) - 1, (at / 100 * 0.01f) - 0.5f, 0.5f), Opaque);
                }

                var queued = Stopwatch.GetTimestamp();
                var report = stage.Renderer.EndFrame();
                var ended = Stopwatch.GetTimestamp();
                if (frame >= 40)
                {
                    allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                    queue.Add(Stopwatch.GetElapsedTime(start, queued).TotalMilliseconds);
                    record.Add(Stopwatch.GetElapsedTime(queued, ended).TotalMilliseconds);
                    card.Add(report.FrameTime.TotalMilliseconds);
                    calls = report.MeshDrawCalls;
                }
            }

            TestContext.Out.WriteLine(
                $"{what}: {calls} draw calls, queued {Of(queue, 0.5)} ms, recorded and submitted {Of(record, 0.5)} (99%: {Of(record, 0.99)}), frame {Of(card, 0.5)}");
            return allocated;
        }

        static string Of(List<double> times, double share)
        {
            times.Sort();
            return times[(int)(times.Count * share)].ToString("F2", CultureInfo.InvariantCulture);
        }
    }
}
