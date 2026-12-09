// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another;
// Allocation.Measure needs that too, because the runtime charges memory it shares between threads to
// whichever thread is calling.
[NonParallelizable]
public class EventPumpAllocationTests
{
    private const string Title = "Economicon allocation test";
    private const int Width = 320;
    private const int Height = 180;

    // Enough frames that a stray allocation of a few bytes a frame cannot hide in the count, and few enough
    // that the test stays far inside a fast test's 1 s: T1 measured a frame at 0.0013 ms.
    private const int WarmUpFrames = 64;
    private const int MeasuredFrames = 1024;

    private App _app;
    private Window _window;
    private EventPump _pump;

    [OneTimeSetUp]
    public void CreateTheAppAHiddenWindowAndThePump()
    {
        _app = new App(createGpuDevice: false);
        _window = new Window(_app, Title, Width, Height);
        _pump = new EventPump(_app);
    }

    [OneTimeTearDown]
    public void DisposeTheWindowAndTheApp()
    {
        _window.Dispose();
        _app.Dispose();
    }

    [Test]
    public void NextFrame_FrameAfterFrameWithNothingPending_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => _pump.NextFrame());

        Assert.That(allocated, Is.Zero);
    }
}
