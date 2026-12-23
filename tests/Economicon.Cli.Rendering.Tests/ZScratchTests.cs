// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

[TestFixture]
[NonParallelizable]
public sealed class ZScratchTests
{
    [Test]
    public void FullSize()
    {
        using var load = WidgetsLoad.Full();
        TestContext.Out.WriteLine($"widgets={load.WidgetCount} panels={load.Panels} gpu={load.GpuBackend}");
        var before = load.BytesTheOtherThreadsAllocated;
        var allocated = Allocation.Measure(4, 64, _ =>
        {
            load.BeforeTick();
            load.RunTick();
        });
        TestContext.Out.WriteLine($"allocated={allocated} othersDelta={load.BytesTheOtherThreadsAllocated - before} othersTotal={load.BytesTheOtherThreadsAllocated}");
        TestContext.Out.WriteLine(load.LastFrameJson);
        TestContext.Out.WriteLine(load.Produced);
    }
}
