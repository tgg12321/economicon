// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

[NonParallelizable]
public class MeshLoadTestsFullSize
{
    [Test]
    [Category("Slow")]
    public void UploadDrawsEveryNewMeshAndReplacesTheVisibleField()
    {
        using var suite = new PresentationSuite();
        var scene = suite.Scenarios().Single(s => string.Equals(s.Name, "presentation:mesh-upload", StringComparison.Ordinal));
        Assert.That(scene.MeasuredTicks, Is.GreaterThanOrEqualTo(1000));
        var limit = TimeSpan.FromMilliseconds(13.9);
        Assert.That(scene.Budget, Is.EqualTo(new TickBudget(limit, limit, limit)));
        Assert.That(scene.MayAllocate, Is.False);
        var tick = scene.Start(TimeProvider.System);

        // Until the upload has been drawn, and at most the scenario's own pass: the frames after it are all alike,
        // and a thousand of them took twenty minutes on a CI machine without a GPU.
        for (var i = 0; i < scene.WarmUpTicks + scene.MeasuredTicks && !suite.MeshUploadFinished; i++)
        {
            tick(i);
        }

        Assert.That(scene.Produced!(), Does.Contain("16 new meshes and 1 replacement, 501024 bytes"));
        using var frame = JsonDocument.Parse(scene.LastTickJson!());
        Assert.That(frame.RootElement.GetProperty("meshInstancesDrawn").GetInt32(), Is.EqualTo(10016));
        Assert.That(frame.RootElement.GetProperty("meshesPending").GetInt32(), Is.Zero);
        Assert.That(frame.RootElement.GetProperty("meshDrawCalls").GetInt32(), Is.EqualTo(20));
    }

    [Test]
    [Category("Slow")]
    public void MeshLoadReportsCompletedFramesAndFourMaterials()
    {
        using var suite = new PresentationSuite();
        var scene = suite.Scenarios().Single(s => string.Equals(s.Name, "presentation:mesh-load", StringComparison.Ordinal));
        Assert.That(scene.MeasuredTicks, Is.GreaterThanOrEqualTo(1000));
        Assert.That(scene.Budget, Is.EqualTo(new TickBudget(
            TimeSpan.FromMilliseconds(3), TimeSpan.FromMilliseconds(6.9), TimeSpan.FromMilliseconds(13.9))));
        Assert.That(scene.MayAllocate, Is.False);
        Assert.That(scene.BytesAllowedPerTick, Is.Zero);
        Assert.That(scene.SavePicture, Is.Not.Null);
        var sample = new BenchmarkScenario("bench-mesh:sample", 3, 5, scene.Budget, scene.Start)
        {
            Produced = scene.Produced,
            LastTickJson = scene.LastTickJson,
            AllocatedOnOtherThreads = scene.AllocatedOnOtherThreads,
        };
        using var output = new StringWriter();
        using var error = new StringWriter();
        Program.Run(
            ["bench", "bench-mesh", "--json", "--baselines", Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())],
            output, error, TimeProvider.System,
            static () => new BenchmarkHost(new Machine("Fake CPU", "x64", "linux", 4), "0-3", null), sample);
        Assert.That(error.ToString(), Is.Empty);
        using var report = JsonDocument.Parse(output.ToString());
        var pass = report.RootElement.GetProperty("scenarios")[0];
        Assert.That(pass.GetProperty("produced").GetString(), Does.Match("80000 instances over 8 frames on .+, .+"));
        Assert.That(pass.GetProperty("hitches").GetInt32(), Is.InRange(0, 5));
        foreach (var field in new[] { "medianNanoseconds", "percentile99Nanoseconds", "maximumNanoseconds" })
        {
            Assert.That(pass.GetProperty(field).GetInt64(), Is.Positive);
        }

        var frame = pass.GetProperty("lastTick");
        Assert.That(pass.GetProperty("allocatedBytes").GetInt64(), Is.Zero);
        Assert.That(frame.GetProperty("completedFrame").GetInt64(),
            Is.EqualTo(frame.GetProperty("submittedFrame").GetInt64()));
        var passes = frame.GetProperty("passes");
        Assert.That(passes.EnumerateArray().Select(p => p.GetProperty("pass").GetString()),
            Is.EqualTo(["shadows", "scene", "overlays", "ui"]));
        Assert.That(passes[1].GetProperty("spritesDrawn").GetInt32(), Is.EqualTo(1));
        Assert.That(passes[2].GetProperty("spritesDrawn").GetInt32(), Is.EqualTo(8));
        Assert.That(frame.GetProperty("targetWidth").GetInt32(), Is.EqualTo(2560));
        Assert.That(frame.GetProperty("targetHeight").GetInt32(), Is.EqualTo(1440));
        foreach (var item in new[] { frame, passes[1] })
        {
            Assert.That(item.GetProperty("meshInstancesDrawn").GetInt32(), Is.EqualTo(10000));
            Assert.That(item.GetProperty("meshInstancesSkipped").GetInt32(), Is.Zero);
            Assert.That(item.GetProperty("meshBatches").GetInt32(), Is.EqualTo(4));
            Assert.That(item.GetProperty("meshDrawCalls").GetInt32(), Is.EqualTo(4));
            Assert.That(item.GetProperty("meshesPending").GetInt32(), Is.Zero);
            Assert.That(item.GetProperty("meshUploadedBytes").GetInt32(), Is.Zero);
        }
    }
}
