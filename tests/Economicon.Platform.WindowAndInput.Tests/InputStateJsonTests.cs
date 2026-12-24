// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// The frame's input state as JSON: what a frame report or the control API hands an agent that has no window
/// to look at.
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another;
// Allocation.Measure needs that too.
[NonParallelizable]
public class InputStateJsonTests
{
    private const string Title = "Economicon input state JSON test";
    private const int Width = 320;
    private const int Height = 180;

    private const string PadName = "Economicon JSON test pad";

    private const string Typed = "a dispatch nobody else should read";

    private const int WarmUpFrames = 8;
    private const int MeasuredFrames = 64;

    private static readonly string[] OnlyW = ["W"];
    private static readonly string[] WThenSpace = ["W", "Space"];
    private static readonly string[] OnlySpace = ["Space"];
    private static readonly string[] OnlyLeft = ["Left"];
    private static readonly string[] LeftThenRight = ["Left", "Right"];
    private static readonly string[] OnlyRight = ["Right"];
    private static readonly string[] OnlySouth = ["South"];

    private App _app;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;
    private InjectedDevice _pad;

    // SDL reads the pads the machine itself has, and the owner games on this PC while agents work, so a real
    // controller may be plugged in while these run. The first frame below takes in whatever the machine
    // reports, before the test's own pad is plugged in, and this holds how many of those there were.
    private int _padsTheMachineReports;

    [OneTimeSetUp]
    public void CreateTheAppAHiddenWindowThePumpAndAGamepad()
    {
        _app = VirtualGamepadApp.Create();
        _window = new Window(_app, Title, Width, Height);
        _pump = new EventPump(_app);
        _injected = new InjectedInput(_window);
        _pump.NextFrame();
        _padsTheMachineReports = _pump.Input.GamepadCount;

        _pad = new InjectedDevice(_app, PadName);
        _pump.NextFrame();
    }

    [OneTimeTearDown]
    public void UnplugThePadAndDisposeTheWindowAndTheApp()
    {
        _pad.Unplug();
        _window.Dispose();
        _app.Dispose();
    }

    [SetUp]
    public void DrainWhateverIsWaiting()
    {
        _pump.NextFrame();
        _pump.NextFrame();
    }

    // What is held carries over between frames, and so between tests: a key, button or stick one test left
    // down would be in the next one's state whatever that test injected. Losing the keyboard lets go of
    // every key and mouse button, and the pad is let go of by hand.
    [TearDown]
    public void LetGoOfEverythingAndDrainIt()
    {
        _pad.ReleaseButton(GamepadButton.South);
        _pad.MoveAxis(GamepadAxis.LeftX, 0);
        _pad.MoveAxis(GamepadAxis.RightTrigger, 0);
        _injected.LoseFocus();
        _pump.NextFrame();
        _pump.NextFrame();
    }

    [Test]
    public void Write_AfterAFrame_HoldsThatFramesNumber()
    {
        using var state = StateOfTheFrame();

        Assert.That(state.RootElement.GetProperty("frame").GetInt64(), Is.EqualTo(_pump.Input.Frame));
    }

    [Test]
    public void Write_AfterAFrameThatSawTheWindowFocusedAndAskedToClose_HoldsBoth()
    {
        _injected.GainFocus();
        _injected.RequestClose();

        using var state = StateOfTheFrame();

        var window = state.RootElement.GetProperty("window");
        Assert.Multiple(() =>
        {
            Assert.That(window.GetProperty("focused").GetBoolean(), Is.True);
            Assert.That(window.GetProperty("closeRequested").GetBoolean(), Is.True);
        });
    }

    [Test]
    public void Write_AfterAFrameOfKeys_HoldsTheKeysHeldPressedAndReleasedByName()
    {
        _injected.PressKey(Key.W);
        _injected.PressKey(Key.Space);
        _injected.ReleaseKey(Key.Space);

        using var state = StateOfTheFrame();

        var keys = state.RootElement.GetProperty("keys");
        Assert.Multiple(() =>
        {
            Assert.That(Names(keys, "held"), Is.EqualTo(OnlyW));
            Assert.That(Names(keys, "pressed"), Is.EqualTo(WThenSpace));
            Assert.That(Names(keys, "released"), Is.EqualTo(OnlySpace));
        });
    }

    [Test]
    public void Write_AfterAFrameWithNoKeyTouched_HoldsEmptyKeySets()
    {
        using var state = StateOfTheFrame();

        var keys = state.RootElement.GetProperty("keys");
        Assert.Multiple(() =>
        {
            Assert.That(Names(keys, "held"), Is.Empty);
            Assert.That(Names(keys, "pressed"), Is.Empty);
            Assert.That(Names(keys, "released"), Is.Empty);
        });
    }

    [Test]
    public void Write_AfterAFrameOfTheMouse_HoldsThePlaceTheMovementTheWheelAndTheButtons()
    {
        _injected.MoveMouse(x: 48.5f, y: 24.25f, movementX: 4, movementY: 2);
        _injected.PressMouseButton(MouseButton.Left, x: 48.5f, y: 24.25f);
        _injected.PressMouseButton(MouseButton.Right, x: 48.5f, y: 24.25f);
        _injected.ReleaseMouseButton(MouseButton.Right, x: 48.5f, y: 24.25f);
        _injected.ScrollWheel(x: 0, y: 2);

        using var state = StateOfTheFrame();

        var mouse = state.RootElement.GetProperty("mouse");
        Assert.Multiple(() =>
        {
            Assert.That(mouse.GetProperty("x").GetSingle(), Is.EqualTo(48.5f));
            Assert.That(mouse.GetProperty("y").GetSingle(), Is.EqualTo(24.25f));
            Assert.That(mouse.GetProperty("movementX").GetSingle(), Is.EqualTo(4));
            Assert.That(mouse.GetProperty("movementY").GetSingle(), Is.EqualTo(2));
            Assert.That(mouse.GetProperty("wheelX").GetSingle(), Is.Zero);
            Assert.That(mouse.GetProperty("wheelY").GetSingle(), Is.EqualTo(2));
            Assert.That(Names(mouse, "held"), Is.EqualTo(OnlyLeft));
            Assert.That(Names(mouse, "pressed"), Is.EqualTo(LeftThenRight));
            Assert.That(Names(mouse, "released"), Is.EqualTo(OnlyRight));
        });
    }

    [Test]
    public void Write_AfterAFrameOfAGamepad_HoldsItsIdNameButtonsAndAxes()
    {
        _pad.PressButton(GamepadButton.South);
        _pad.MoveAxis(GamepadAxis.LeftX, -1f);
        _pad.MoveAxis(GamepadAxis.RightTrigger, 1f);

        using var state = StateOfTheFrame();

        var pads = state.RootElement.GetProperty("gamepads");
        var pad = ThePadThisFixturePluggedIn(state);
        var buttons = pad.GetProperty("buttons");
        var axes = pad.GetProperty("axes");
        Assert.Multiple(() =>
        {
            Assert.That(pads.GetArrayLength(), Is.EqualTo(_padsTheMachineReports + 1));
            Assert.That(pad.GetProperty("id").GetUInt32(), Is.EqualTo(_pad.Id.Number));
            Assert.That(pad.GetProperty("name").GetString(), Is.EqualTo(PadName));
            Assert.That(pad.GetProperty("connected").GetBoolean(), Is.True);
            Assert.That(pad.GetProperty("added").GetBoolean(), Is.False);
            Assert.That(Names(buttons, "held"), Is.EqualTo(OnlySouth));
            Assert.That(Names(buttons, "pressed"), Is.EqualTo(OnlySouth));
            Assert.That(Names(buttons, "released"), Is.Empty);
            Assert.That(axes.GetProperty("leftX").GetSingle(), Is.EqualTo(-1f));
            Assert.That(axes.GetProperty("leftY").GetSingle(), Is.Zero);
            Assert.That(axes.GetProperty("rightTrigger").GetSingle(), Is.EqualTo(1f).Within(1f / 32767f));
        });
    }

    [Test]
    public void Write_AfterAFrameWithNoGamepadEvent_HoldsThePadStillPluggedIn()
    {
        using var state = StateOfTheFrame();

        Assert.That(
            state.RootElement.GetProperty("gamepads").GetArrayLength(),
            Is.EqualTo(_padsTheMachineReports + 1));
        Assert.That(
            ThePadThisFixturePluggedIn(state).GetProperty("connected").GetBoolean(),
            Is.True,
            "the pad is still in the state in a frame that said nothing about it");
    }

    // Compact, because a frame report and the control API carry it over a wire and an agent reads it with a
    // tool rather than by eye: no line ending and no space outside a name or a value.
    [Test]
    public void Write_AfterAFrame_IsOneCompactLine()
    {
        _injected.PressKey(Key.W);
        _pump.NextFrame();

        var json = Json();

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.Not.Contain("\n"));
            Assert.That(json, Does.Not.Contain(": "));
        });
    }

    // The state is written only when it is asked for: a frame that serialized would be a frame that
    // allocates, which is the one thing a frame may not do.
    [Test]
    public void NextFrame_WithEventsWaitingEveryFrame_WritesNoJsonUntilItIsAsked()
    {
        var running = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => InjectAFrame());

        var asking = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            _ =>
            {
                InjectAFrame();
                using var output = new MemoryStream();
                InputStateJson.Write(_pump.Input, output);
            });

        Assert.Multiple(() =>
        {
            Assert.That(running, Is.Zero);
            Assert.That(asking, Is.GreaterThan(0));
        });
    }

    [Test]
    public void Write_AFrameWithTheBoundActionsResolved_HoldsTheActiveOnesAndLeavesTheRestOut()
    {
        var bindings = new InputBindings();
        using var pack = BindingPack.Holding($$"""
            [
              { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:walk-on-w",
                "action": "{{BindingPack.Id}}:walk", "device": "keyboard", "input": "W" },
              { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:fire-on-space",
                "action": "{{BindingPack.Id}}:fire", "device": "keyboard", "input": "Space" }
            ]
            """);
        Assert.That(pack.LoadInto(bindings).Errors, Is.Empty);

        _injected.PressKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        using var state = JsonDocument.Parse(JsonWith(bindings));

        var actions = state.RootElement.GetProperty("actions");
        Assert.That(actions.GetArrayLength(), Is.EqualTo(1), "the action nothing pressed is left out");
        var walk = actions[0];
        Assert.Multiple(() =>
        {
            Assert.That(walk.GetProperty("id").GetString(), Is.EqualTo($"{BindingPack.Id}:walk"));
            Assert.That(walk.GetProperty("held").GetBoolean(), Is.True);
            Assert.That(walk.GetProperty("pressed").GetBoolean(), Is.True);
            Assert.That(walk.GetProperty("released").GetBoolean(), Is.False);
            Assert.That(walk.GetProperty("value").GetSingle(), Is.EqualTo(1));
        });
    }

    /// <summary>
    /// A frame whose pointer the interface took shows the claim where an agent reads a frame: the mouse
    /// button and the wheel are in the frame's own state, because the player really did press and turn them,
    /// and the action they bind is not among the frame's active actions.
    /// </summary>
    [Test]
    public void Write_AFrameWhosePointerTheInterfaceTook_HoldsTheButtonAndTheWheelButNoMouseAction()
    {
        var bindings = new InputBindings();
        using var pack = BindingPack.Holding($$"""
            [
              { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:select-on-the-left-button",
                "action": "{{BindingPack.Id}}:select", "device": "mouse", "input": "Left" },
              { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:zoom-on-the-wheel",
                "action": "{{BindingPack.Id}}:zoom", "device": "mouse", "input": "WheelUp" },
              { "type": "{{InputBindings.DefType}}", "id": "{{BindingPack.Id}}:walk-on-w",
                "action": "{{BindingPack.Id}}:walk", "device": "keyboard", "input": "W" }
            ]
            """);
        Assert.That(pack.LoadInto(bindings).Errors, Is.Empty);

        _injected.PressMouseButton(MouseButton.Left, 8, 8);
        _injected.ScrollWheel(0, 1);
        _injected.PressKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input, new TakenInput { PointerIsTaken = true });
        var line = JsonWith(bindings);
        TestContext.Out.WriteLine(line);
        using var state = JsonDocument.Parse(line);

        var mouse = state.RootElement.GetProperty("mouse");
        Assert.Multiple(() =>
        {
            Assert.That(Names(mouse, "held"), Does.Contain("Left"), "the button the player really held");
            Assert.That(mouse.GetProperty("wheelY").GetSingle(), Is.EqualTo(1), "the wheel it really turned");
            Assert.That(
                state.RootElement.GetProperty("actions").EnumerateArray()
                    .Select(action => action.GetProperty("id").GetString()),
                Is.EqualTo(new[] { $"{BindingPack.Id}:walk" }),
                "the keyboard's action alone");
        });
    }

    [Test]
    public void Write_AFrameWithNoBindingsToRead_HoldsNoActionsAtAll()
    {
        using var state = StateOfTheFrame();

        Assert.That(state.RootElement.TryGetProperty("actions", out _), Is.False);
    }

    [Test]
    public void Write_AfterAFrameOfTypingAndAKey_HoldsHowManyThingsTheKeyboardDidAndHowManyWereDropped()
    {
        _window.StartTextInput();
        _injected.TypeText("a");
        _injected.PressKey(Key.Left);

        using var state = StateOfTheFrame();

        _window.StopTextInput();
        var events = state.RootElement.GetProperty("events");
        Assert.Multiple(() =>
        {
            Assert.That(events.GetProperty("received").GetInt32(), Is.EqualTo(2));
            Assert.That(events.GetProperty("dropped").GetInt32(), Is.Zero);
        });
    }

    // A frame report and the control API are read, logged and kept where what somebody typed has no business
    // being: the state says how much text there was and never what it said.
    [Test]
    public void Write_AfterAFrameOfTyping_HoldsNoneOfTheTextItself()
    {
        _window.StartTextInput();
        _injected.TypeText(Typed);
        _pump.NextFrame();

        var json = Json();

        _window.StopTextInput();
        Assert.Multiple(() =>
        {
            Assert.That(_pump.Input.EventCount, Is.EqualTo(1), "the text did reach the frame");
            Assert.That(json, Does.Not.Contain(Typed));
        });
    }

    private string JsonWith(InputBindings bindings)
    {
        using var output = new MemoryStream();
        InputStateJson.Write(_pump.Input, bindings, output);
        return Encoding.UTF8.GetString(output.ToArray());
    }

    private void InjectAFrame()
    {
        _injected.PressKey(Key.W);
        _injected.ReleaseKey(Key.W);
        _injected.MoveMouse(x: 8, y: 8, movementX: 1, movementY: 1);
        _pump.NextFrame();
    }

    private JsonDocument StateOfTheFrame()
    {
        _pump.NextFrame();
        return JsonDocument.Parse(Json());
    }

    private string Json()
    {
        using var output = new MemoryStream();
        InputStateJson.Write(_pump.Input, output);
        return Encoding.UTF8.GetString(output.ToArray());
    }

    // A pad the machine itself has stands in the state beside the injected one, so the test's pad is picked
    // out by the id it was plugged in under rather than by its place in the list.
    private JsonElement TheInjectedPad(JsonElement pads) =>
        pads.EnumerateArray().Single(pad => pad.GetProperty("id").GetUInt32() == _pad.Id.Number);
    // The one gamepad in the state with this fixture's pad's id. The state holds every pad the system
    // reports, and a real pad plugged into the PC the tests run on is one of them: the owner games on this
    // PC while agents work.
    private JsonElement ThePadThisFixturePluggedIn(JsonDocument state)
    {
        var matching = state.RootElement.GetProperty("gamepads")
            .EnumerateArray()
            .Where(each => each.GetProperty("id").GetUInt32() == _pad.Id.Number)
            .ToArray();

        Assert.That(matching, Has.Length.EqualTo(1), "the pad this fixture plugged in, once");
        return TheInjectedPad(state.RootElement.GetProperty("gamepads"));
    }

    private static string[] Names(JsonElement of, string set) =>
        [.. of.GetProperty(set).EnumerateArray().Select(name => name.GetString() ?? "")];
}
