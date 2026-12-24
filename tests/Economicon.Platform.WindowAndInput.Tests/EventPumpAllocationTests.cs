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

    private static readonly NamespacedId Walk = new($"{BindingPack.Id}:walk");
    private static readonly NamespacedId Select = new($"{BindingPack.Id}:select");
    private static readonly NamespacedId Fire = new($"{BindingPack.Id}:fire");
    private static readonly NamespacedId Steer = new($"{BindingPack.Id}:steer");

    // Two actions on one key, one of them naming a modifier the burst holds: the frame has to pick the
    // longer match of the two, which is the work a key carrying modifiers adds to resolving (T3).
    private static readonly NamespacedId Sprint = new($"{BindingPack.Id}:sprint");
    private static readonly NamespacedId Creep = new($"{BindingPack.Id}:creep");

    // The action a command is given for, and the mod-like command type it gives: Space goes down and comes
    // up in every frame of the burst, so a command is submitted in every measured frame.
    private static readonly NamespacedId Give = new($"{BindingPack.Id}:give");
    private static readonly NamespacedId GiveCommand = new($"{BindingPack.Id}:give-one");

    // Enough frames that a stray allocation of a few bytes a frame cannot hide in the count, and few enough
    // that the test stays far inside a fast test's 1 s: T1 measured a frame at 0.0013 ms.
    private const int WarmUpFrames = 64;
    private const int MeasuredFrames = 1024;

    // Room for the payload the mapped command writes, as a host passes its session's own limit in.
    private const int PayloadByteLimit = 64;

    private App _app;
    private JsonLinesLog _log;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;
    private InjectedDevice _pad;
    private InputBindings _bindings;
    private ActionCommands _commands;
    private int _submitted;

    [OneTimeSetUp]
    public void CreateTheAppTheLogAHiddenWindowThePumpAndAGamepad()
    {
        _app = VirtualGamepadApp.Create();

        // Nowhere, because what is measured is the thread that logs: the lines themselves are copied into
        // the log's own buffers and written by a thread of its own.
        _log = new JsonLinesLog(Stream.Null, world: 1, level);
        var logger = _log.CreateLogger("economicon.platform.input");

        _window = new Window(_app, Title, Width, Height, log: logger);
        _pump = new EventPump(_app, logger);
        _injected = new InjectedInput(_window);
        _pad = new InjectedDevice(_app, PadName);
        _bindings = LoadedBindings();
        _commands = MappedCommands();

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

    // The actions a pack bound, resolved from every frame's state: the table and the states are built when
    // the content loads, so a frame reads them and writes nothing new.
    [Test]
    public void NextFrame_WithTheBoundActionsResolvedEveryFrame_AllocatesNothing()
    {
        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            frame =>
            {
                InjectAFrameOfPlay(frame);
                _bindings.Resolve(_pump.Input);
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // The last frame's actions: proof the measured frames really resolved what was injected. The
            // last frame is an odd-numbered one, which lets the pad's button go and pushes its stick right
            // over.
            Assert.That(_bindings.Action(Walk).IsHeld, Is.True, "W is held every frame");
            Assert.That(_bindings.Action(Walk).WasPressed, Is.False, "it was already on the frame before");
            Assert.That(_bindings.Action(Select).IsHeld, Is.True);
            Assert.That(_bindings.Action(Fire).WasReleased, Is.True);
            Assert.That(_bindings.Action(Fire).IsHeld, Is.False);
            Assert.That(_bindings.Action(Steer).Value, Is.EqualTo(1f).Within(1f / 32767f));

            // The longer match on E won it, so the measured frames really ran the modifier path rather
            // than falling through it: the bare binding on that key stayed off while Control was held.
            Assert.That(_bindings.Action(Sprint).IsHeld, Is.True, "Control and E are both held every frame");
            Assert.That(_bindings.Action(Creep).IsHeld, Is.False, "the bare binding on E lost the key to it");
        });
    }

    // The command a bound action gives, submitted in every frame it was pressed in: the map is built when
    // the host maps its actions and the payload is written into a buffer of the glue's own, so a frame that
    // gives a command writes nothing new.
    [Test]
    public void NextFrame_WithABoundActionsCommandSubmittedEveryFrame_AllocatesNothing()
    {
        _submitted = 0;

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            frame =>
            {
                InjectAFrameOfPlay(frame);
                _bindings.Resolve(_pump.Input);
                _commands.SubmitWhatWasPressed(_bindings);
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);

            // Proof the measured frames really submitted: Space goes down and comes up in every one of
            // them, and the warm-up frames gave their commands too.
            Assert.That(_submitted, Is.EqualTo(WarmUpFrames + MeasuredFrames));
            Assert.That(_bindings.Action(Give).WasPressed, Is.True);
        });
    }

    // The same command given by a screen rather than by a key: a click on a bound button submits it outright,
    // through the same map and the same payload buffer, so that frame writes nothing new either.
    [Test]
    public void Submit_ACommandGivenByAScreenEveryFrame_AllocatesNothing()
    {
        _submitted = 0;

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => _commands.Submit(Give));

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_submitted, Is.EqualTo(WarmUpFrames + MeasuredFrames), "every frame gave the command");
        });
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

        // Held through the whole burst, so every measured frame has a key with two bindings on it and a
        // modifier down that one of them names.
        _injected.PressKey(Key.LeftControl);
        _injected.PressKey(Key.E);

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

    // The one action a command is mapped to, as a host maps its own before it plays. The submission counts
    // rather than reaching a session: what is measured is the frame, and a session of its own is measured
    // where it belongs (work/m2-play-sessions).
    private ActionCommands MappedCommands()
    {
        var commands = new ActionCommands(
            (_, _) => _submitted++, PayloadByteLimit);
        commands.Add(Give, GiveCommand, static payload => payload.WriteInt64(1));
        return commands;
    }

    // A pack of bindings of every kind, loaded before the measured frames as a game loads its content: two
    // keys on one action, a mouse button, a gamepad button and a stick, so every branch of resolving runs.
    private static InputBindings LoadedBindings()
    {
        using var pack = BindingPack.Holding($$"""
            [
              { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:walk-on-w",
                "action": "{{Walk}}", "device": "keyboard", "input": "W" },
              { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:walk-on-up",
                "action": "{{Walk}}", "device": "keyboard", "input": "Up" },
              { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:select-on-click",
                "action": "{{Select}}", "device": "mouse", "input": "Left" },
              { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:fire-on-south",
                "action": "{{Fire}}", "device": "gamepad", "input": "South" },
              { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:steer-on-left-x",
                "action": "{{Steer}}", "device": "gamepad", "input": "LeftX" },
              { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:give-on-space",
                "action": "{{Give}}", "device": "keyboard", "input": "Space" },
              { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:sprint-on-control-e",
                "action": "{{Sprint}}", "device": "keyboard", "input": "E", "modifiers": ["control"] },
              { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:creep-on-e",
                "action": "{{Creep}}", "device": "keyboard", "input": "E" }
            ]
            """);
        var bindings = new InputBindings();
        var load = pack.LoadInto(bindings);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return bindings;
    }
}
