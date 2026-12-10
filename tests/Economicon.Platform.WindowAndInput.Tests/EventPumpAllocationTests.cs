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
    private InjectedInput _injected;

    [OneTimeSetUp]
    public void CreateTheAppAHiddenWindowAndThePump()
    {
        _app = new App(createGpuDevice: false, readGamepads: true);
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

    [Test]
    public void NextFrame_FrameAfterFrameWithNothingPending_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => _pump.NextFrame());

        Assert.That(allocated, Is.Zero);
    }

    // Draining events is where allocation would hide: a managed string or a boxed event a frame would be
    // thousands of bytes over a second of play. The later tasks add their event kinds to this burst.
    [Test]
    public void NextFrame_WithWindowEventsWaitingEveryFrame_AllocatesNothing()
    {
        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            _ =>
            {
                _injected.GainFocus();
                _injected.RequestClose();
                _injected.LoseFocus();
                _pump.NextFrame();
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // The last frame's state: proof the measured frames really drained what was injected.
            Assert.That(_pump.Input.WindowCloseRequested, Is.True);
            Assert.That(_pump.Input.WindowFocused, Is.False);
        });
    }

    // The burst a frame of play really carries: several keys going down and coming up, the system repeating
    // a held key, the mouse moving, a click, the wheel and the window's own events. Reading a key or button
    // name, or boxing an event, would show up here as bytes a frame.
    [Test]
    public void NextFrame_WithKeysMouseAndWheelWaitingEveryFrame_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => InjectAFrameOfPlay());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // The last frame's state: proof the measured frames really drained what was injected.
            Assert.That(_pump.Input.IsKeyHeld(Key.W), Is.True);
            Assert.That(_pump.Input.WasKeyReleased(Key.Space), Is.True);
            Assert.That(_pump.Input.IsMouseButtonHeld(MouseButton.Left), Is.True);
            Assert.That(_pump.Input.MouseX, Is.EqualTo(64));
            Assert.That(_pump.Input.MouseMovementX, Is.EqualTo(8));
            Assert.That(_pump.Input.WheelY, Is.EqualTo(2));
        });
    }

    private void InjectAFrameOfPlay()
    {
        _injected.GainFocus();

        _injected.PressKey(Key.W);
        _injected.PressKey(Key.LeftShift);
        _injected.RepeatKey(Key.W);
        _injected.PressKey(Key.Space);
        _injected.ReleaseKey(Key.Space);
        _injected.ReleaseKey(Key.LeftShift);

        _injected.MoveMouse(x: 56, y: 24, movementX: 4, movementY: 2);
        _injected.MoveMouse(x: 60, y: 26, movementX: 2, movementY: 1);
        _injected.MoveMouse(x: 64, y: 28, movementX: 2, movementY: 1);
        _injected.PressMouseButton(MouseButton.Left, x: 64, y: 28);
        _injected.PressMouseButton(MouseButton.Right, x: 64, y: 28);
        _injected.ReleaseMouseButton(MouseButton.Right, x: 64, y: 28);
        _injected.ScrollWheel(x: 0, y: 1);
        _injected.ScrollWheel(x: 0, y: 1);

        _pump.NextFrame();
    }
}
