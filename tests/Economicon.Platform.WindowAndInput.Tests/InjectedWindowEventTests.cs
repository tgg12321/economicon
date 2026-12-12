// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class InjectedWindowEventTests
{
    private const string Title = "Economicon injected window event test";
    private const int Width = 320;
    private const int Height = 180;

    private App _app;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;

    [OneTimeSetUp]
    public void CreateTheAppAHiddenWindowThePumpAndInjection()
    {
        _app = new App(createGpuDevice: false);
        _window = new Window(_app, Title, Width, Height);
        _pump = new EventPump(_app);
        _injected = new InjectedInput(_window);
    }

    [OneTimeTearDown]
    public void DisposeTheWindowAndTheApp()
    {
        _window.Dispose();
        _app.Dispose();
    }

    // Every test starts from a frame with nothing waiting, so no event another test injected is still in
    // SDL's queue.
    [SetUp]
    public void DrainWhateverIsWaiting()
    {
        _pump.NextFrame();
        _pump.NextFrame();
    }

    // The pump is the only way in: an injected event sits in SDL's own queue, which SDL_PollEvent alone
    // empties, so a state that showed it earlier would be reading it from somewhere else.
    [Test]
    public void RequestClose_UntilThePumpRuns_IsInNoInputState()
    {
        _injected.RequestClose();

        Assert.That(_pump.Input.WindowCloseRequested, Is.False);
    }

    [Test]
    public void RequestClose_InTheFirstFrameAfterIt_IsReported()
    {
        _injected.RequestClose();

        _pump.NextFrame();

        Assert.That(_pump.Input.WindowCloseRequested, Is.True);
    }

    [Test]
    public void RequestClose_InTheFrameAfterTheOneThatSawIt_IsNoLongerReported()
    {
        _injected.RequestClose();
        _pump.NextFrame();

        _pump.NextFrame();

        Assert.That(_pump.Input.WindowCloseRequested, Is.False);
    }

    [Test]
    public void GainFocus_UntilThePumpRuns_IsInNoInputState()
    {
        _injected.LoseFocus();
        _pump.NextFrame();

        _injected.GainFocus();

        Assert.That(_pump.Input.WindowFocused, Is.False);
    }

    [Test]
    public void GainFocus_InTheFirstFrameAfterIt_IsReported()
    {
        _injected.GainFocus();

        _pump.NextFrame();

        Assert.That(_pump.Input.WindowFocused, Is.True);
    }

    [Test]
    public void LoseFocus_UntilThePumpRuns_LeavesTheWindowFocused()
    {
        _injected.GainFocus();
        _pump.NextFrame();

        _injected.LoseFocus();

        Assert.That(_pump.Input.WindowFocused, Is.True);
    }

    [Test]
    public void LoseFocus_InTheFirstFrameAfterIt_IsReported()
    {
        _injected.GainFocus();
        _pump.NextFrame();

        _injected.LoseFocus();
        _pump.NextFrame();

        Assert.That(_pump.Input.WindowFocused, Is.False);
    }

    // SDL takes a pushed event from any thread, which is what lets a tool or the control API inject while a
    // frame loop owns the pump's thread. A thread of the test's own, not the pool's: the pool may hand back
    // the very thread NUnit is running on.
    [Test]
    public void RequestClose_InjectedFromAnotherThread_IsReportedInTheFirstFrameAfterIt()
    {
        var injecting = new Thread(_injected.RequestClose);
        injecting.Start();
        injecting.Join();

        _pump.NextFrame();

        Assert.That(_pump.Input.WindowCloseRequested, Is.True);
    }

    // Focus is held, unlike the close request: a frame with nothing waiting changes nothing.
    [Test]
    public void WindowFocused_InAFrameWithNothingWaiting_StaysWhatTheLastFocusEventMadeIt()
    {
        _injected.GainFocus();
        _pump.NextFrame();

        _pump.NextFrame();

        Assert.That(_pump.Input.WindowFocused, Is.True);
    }
}
