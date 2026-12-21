// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

[NonParallelizable]
public class GameHostTests
{
    [Test]
    public void HostOwnsTheOnlyAppUntilDisposedOnItsThread()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame);
        using var host = new GameHost(log, settings, 8, 8);
        Assert.Throws<InvalidOperationException>(() =>
        {
            using var duplicate = new App(createGpuDevice: false);
        });

        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                host.Dispose();
            }
            catch (InvalidOperationException error)
            {
                failure = error;
            }
        });
        thread.Start();
        thread.Join();
        Assert.That(failure, Is.Not.Null);
        Assert.That(host.NextFrame(new Rgba(32, 64, 128, 255)).SubmittedFrame, Is.EqualTo(1));
        host.Dispose();
        Assert.Throws<ObjectDisposedException>(() => host.NextFrame(default));
        using var next = new App(createGpuDevice: false);
    }

    // As in OffscreenTargetTests, creating the first GPU device can take seconds under load.
    [OneTimeSetUp]
    public void AttemptInvalidTarget()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var settings = new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            using var invalid = new GameHost(log, settings, 0, 8);
        });
    }

    [Test]
    public void FailedTargetSetupReleasesApp()
    {
        using var next = new App(createGpuDevice: false);
    }
}
