// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using static SDL.SDL3;

namespace Mercator.Render.Tests;

/// <summary>The frame thread when the thread that watches the fences is late, or the device is gone.</summary>
[NonParallelizable]
public unsafe class FenceWatcherTests
{
    private const int FramesInFlight = 2;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(2);

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private ManualResetEventSlim _released;
    private Timer _rescue;

    [SetUp]
    public void SetUp()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _renderer = new Renderer(_app, new RendererSettings(FramesInFlight, 1, 16384), _log);
        _target = _renderer.CreateOffscreenTarget(8, 8);
        _released = new ManualResetEventSlim();
        _rescue = new Timer(_ => _released.Set(), null, Patience, Timeout.InfiniteTimeSpan);
    }

    [TearDown]
    public void TearDown()
    {
        _released.Set();
        _rescue.Dispose();
        _renderer.Dispose();
        _target.Dispose();
        _log.Dispose();
        _app.Dispose();
        _released.Dispose();
    }

    [Test]
    public void Frames_WhileTheWatcherGetsNoProcessor_GoOnWhenTheCardIsDone()
    {
        _renderer.BeforeWatching = _released.Wait;

        Draw(20);
        _renderer.WaitForSubmittedFrames();

        Assert.That(_released.IsSet, Is.False, "the frames waited for the watcher");
        Assert.That(_renderer.RetiredFrame, Is.EqualTo(20));
    }

    [Test]
    public void CompletedFrames_SeenByWhicheverThreadIsFirst_AreStampedOnceAndInOrder()
    {
        var turn = 0;
        _renderer.BeforeWatching = () => Thread.SpinWait(turn++ % 3 * 2000);
        var before = Stopwatch.GetTimestamp();
        for (var frame = 1; frame <= 200; frame++)
        {
            Draw(1);
            _renderer.WaitForSubmittedFrames();
            var finished = _renderer.CompletedTimestamp(frame);
            Assert.That(finished, Is.GreaterThanOrEqualTo(before), $"frame {frame}");
            before = finished;
        }
    }

    [Test]
    public void AFence_TheWatcherIsStillAskingAbout_IsUsedForNoOtherFrame()
    {
        var submitted = new List<nint>();
        var asking = new ManualResetEventSlim();
        var askedAbout = (nint)0;
        var watcher = (Thread?)null;
        var query = _renderer.QueryFence;
        _renderer.BeforeWatching = () => watcher = Thread.CurrentThread;
        _renderer.QueryFence = (device, fence) =>
        {
            if (Thread.CurrentThread == watcher && !asking.IsSet)
            {
                askedAbout = (nint)fence;
                asking.Set();
                _released.Wait();
            }

            return query(device, fence);
        };

        for (var frame = 0; frame < 20; frame++)
        {
            _renderer.BeginFrame(_target, default, clears: 1);
            _renderer.EndFrame(commands =>
            {
                var fence = SDL_SubmitGPUCommandBufferAndAcquireFence(commands);
                submitted.Add((nint)fence);
                return fence;
            });
            Assert.That(asking.Wait(Patience), Is.True, "the watcher never asked");
        }

        Assert.That(_released.IsSet, Is.False, "the frames waited for the watcher");
        Assert.That(submitted.Count(fence => fence == askedAbout), Is.EqualTo(1));
        _released.Set();
        _renderer.WaitForSubmittedFrames();
        Assert.That(_renderer.RetiredFrame, Is.EqualTo(20));
    }

    [Test]
    public void BeginFrame_OnALostDevice_SaysSoInsteadOfWaitingForever()
    {
        var lost = new TaskCompletionSource();
        _renderer.BeforeWatching = () => lost.Task.GetAwaiter().GetResult();
        Draw(FramesInFlight);
        LoseTheDevice();
        lost.SetResult();

        var fault = Assert.Throws<PlatformException>(() => Draw(1));

        Assert.That(_released.IsSet, Is.False, "the frame waited for a fence that never signals");
        Assert.That(fault!.Message, Does.Contain("device was lost"));
    }

    [Test]
    public void EndFrame_WhenTheDeviceWasLostInsideTheFrame_RecordsNothingMore()
    {
        _renderer.BeginFrame(_target, default, clears: 1);
        LoseTheDevice();

        Assert.That(
            () => _renderer.EndFrame(), Throws.TypeOf<PlatformException>().With.Message.Contains("device was lost"));
    }

    private void Draw(int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            _renderer.BeginFrame(_target, default, clears: 1);
            _renderer.EndFrame();
        }
    }

    // What SDL answers for every fence of a lost Direct3D 12 or Vulkan device.
    private void LoseTheDevice()
    {
        var query = _renderer.QueryFence;
        _renderer.QueryFence = (device, fence) => _released.IsSet && query(device, fence);
    }
}
