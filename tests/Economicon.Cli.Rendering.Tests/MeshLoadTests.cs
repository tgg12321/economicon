// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

[NonParallelizable]
public class MeshLoadTests
{
    private MeshLoad _load = null!;

    [OneTimeSetUp]
    public void PrepareScene() => _load = new MeshLoad(8, 4);

    [OneTimeTearDown]
    public void ReleaseScene() => _load.Dispose();

    [Test]
    public void MovingAndReportingTheSceneAllocatesNothing()
    {
        var bytes = Allocation.Measure(5, 10, _ => _load.RunTick());
        Assert.That(bytes, Is.Zero);
        Assert.That(_load.FramesRun, Is.EqualTo(15));
    }
}
