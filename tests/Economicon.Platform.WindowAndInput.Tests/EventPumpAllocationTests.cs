// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// A frame of the pump allocates nothing, which is run twice: once with a log at the level a host runs at,
/// where the window and device lines are written and the key and mouse lines are not, and once with the log
/// at its lowest level, where every key and mouse event of every frame writes a line as well.
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another;
// Allocation.Measure needs that too, because the runtime charges memory it shares between threads to
// whichever thread is calling.
[NonParallelizable]
[TestFixture(LogLevel.Information, TestName = "EventPumpAllocation (verbose input logging off)")]
[TestFixture(LogLevel.Trace, TestName = "EventPumpAllocation (verbose input logging on)")]
public class EventPumpAllocationTests(LogLevel level)
{
    private const string Title = "Economicon allocation test";
    private const int Width = 320;
    private const int Height = 180;

    private const string PadName = "Economicon allocation test pad";

    // Enough frames that a stray allocation of a few bytes a frame cannot hide in the count, and few enough
    // that the test stays far inside a fast test's 1 s: T1 measured a frame at 0.0013 ms.
    private const int WarmUpFrames = 64;
    private const int MeasuredFrames = 1024;

    private App _app;
    private JsonLinesLog _log;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;
    private InjectedDevice _pad;

    [OneTimeSetUp]
    public void CreateTheAppTheLogAHiddenWindowThePumpAndAGamepad()
    {
        _app = new App(createGpuDevice: false, readGamepads: true);

        // Nowhere, because what is measured is the thread that logs: the lines themselves are copied into
        // the log's own buffers and written by a thread of its own.
        _log = new JsonLinesLog(Stream.Null, world: 1, level);
        var logger = _log.CreateLogger("economicon.platform.input");

        _window = new Window(_app, Title, Width, Height, log: logger);
        _pump = new EventPump(_app, logger);
        _injected = new InjectedInput(_window);
        _pad = new InjectedDevice(_app, PadName);

        // The pad has to have arrived before the measured frames: the frame it arrives in reads its name,
        // which is one managed string, and a device arrives once rather than every frame.
        _pump.NextFrame();
    }

    [OneTimeTearDown]
    public void UnplugThePadAndDisposeTheLogTheWindowAndTheApp()
    {
        _pad.Unplug();
        _log.Dispose();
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
    // a held key, the mouse moving, a click, the wheel, the window's own events, and a gamepad whose button
    // and stick move. Reading a key, button or device name, or boxing an event, would show up here as bytes
    // a frame.
    [Test]
    public void NextFrame_WithEveryEventKindWaitingEveryFrame_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, InjectAFrameOfPlay);

        var pad = _pump.Input.FindGamepad(_pad.Id);
        Assert.That(pad, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // The last frame's state: proof the measured frames really drained what was injected. The last
            // frame is an odd-numbered one, which lets the pad's button go and pushes its stick right over.
            Assert.That(_pump.Input.IsKeyHeld(Key.W), Is.True);
            Assert.That(_pump.Input.WasKeyReleased(Key.Space), Is.True);
            Assert.That(_pump.Input.IsMouseButtonHeld(MouseButton.Left), Is.True);
            Assert.That(_pump.Input.MouseX, Is.EqualTo(64));
            Assert.That(_pump.Input.MouseMovementX, Is.EqualTo(8));
            Assert.That(_pump.Input.WheelY, Is.EqualTo(2));
            Assert.That(pad.Name, Is.EqualTo(PadName));
            Assert.That(pad.WasButtonReleased(GamepadButton.South), Is.True);
            Assert.That(pad.Axis(GamepadAxis.LeftX), Is.EqualTo(1f).Within(1f / 32767f));
        });
    }

    // The display scale is read back from the window when the system says it changed, which is the one
    // window event that asks SDL a question rather than carrying its answer.
    [Test]
    public void NextFrame_WithTheDisplayScaleChangingEveryFrame_AllocatesNothing()
    {
        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            _ =>
            {
                _injected.ChangeDisplayScale();
                _pump.NextFrame();
            });

        Assert.That(allocated, Is.Zero);
    }

    // A device that only ever reports the same thing sends nothing, so the pad's button and stick move with
    // the frame number: every measured frame carries a real button and axis event.
    private void InjectAFrameOfPlay(int frame)
    {
        var down = frame % 2 == 0;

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

        if (down)
        {
            _pad.PressButton(GamepadButton.South);
        }
        else
        {
            _pad.ReleaseButton(GamepadButton.South);
        }

        _pad.MoveAxis(GamepadAxis.LeftX, down ? -1f : 1f);
        _pad.MoveAxis(GamepadAxis.RightTrigger, down ? 0f : 1f);

        _pump.NextFrame();
    }
}
