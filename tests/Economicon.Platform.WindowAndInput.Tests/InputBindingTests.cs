// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// Bindings as pack data: a def maps a key, a mouse button, a gamepad button or a gamepad axis to an action
/// ID, and each frame the bound actions are resolved from that frame's input state and read by action ID.
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class InputBindingTests
{
    private const string Title = "Economicon binding test";
    private const int Width = 320;
    private const int Height = 180;

    private const string PadName = "Economicon binding test pad";

    private static readonly NamespacedId Walk = new($"{BindingPack.Id}:walk");
    private static readonly NamespacedId Select = new($"{BindingPack.Id}:select");
    private static readonly NamespacedId Fire = new($"{BindingPack.Id}:fire");
    private static readonly NamespacedId Steer = new($"{BindingPack.Id}:steer");
    private static readonly NamespacedId Zoom = new($"{BindingPack.Id}:zoom");
    private static readonly NamespacedId NothingBindsIt = new($"{BindingPack.Id}:unbound");

    private static readonly NamespacedId[] TheActionsOfEveryKind = [Fire, Select, Steer, Walk];

    // A mouse button binds one, a gamepad button another, and nothing at all binds the third.
    private static readonly NamespacedId[] TheActionsNoKeyBinds = [Select, Fire, NothingBindsIt];

    private App _app;
    private Window _window;
    private EventPump _pump;
    private InjectedInput _injected;

    [OneTimeSetUp]
    public void CreateTheAppAHiddenWindowThePumpAndInjection()
    {
        _app = VirtualGamepadApp.Create();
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

    // Every test starts from a frame with nothing waiting and nothing left down by another test.
    [SetUp]
    public void LetGoOfEveryKeyAndButtonAndDrainWhateverIsWaiting()
    {
        foreach (var key in Enum.GetValues<Key>())
        {
            if (_pump.Input.IsKeyHeld(key))
            {
                _injected.ReleaseKey(key);
            }
        }

        foreach (var button in Enum.GetValues<MouseButton>())
        {
            if (_pump.Input.IsMouseButtonHeld(button))
            {
                _injected.ReleaseMouseButton(button, _pump.Input.MouseX, _pump.Input.MouseY);
            }
        }

        _pump.NextFrame();
        _pump.NextFrame();
    }

    [Test]
    public void Action_BoundToAKeyThatIsHeld_IsHeldAndWasPressed()
    {
        var bindings = Loaded(Binding("walk-on-w", Walk, "keyboard", "W"));

        _injected.PressKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Walk).IsHeld, Is.True);
            Assert.That(bindings.Action(Walk).WasPressed, Is.True);
            Assert.That(bindings.Action(Walk).Value, Is.EqualTo(1));
        });
    }

    [Test]
    public void Action_BoundToAMouseButtonThatIsClicked_IsHeldAndWasPressed()
    {
        var bindings = Loaded(Binding("select-on-click", Select, "mouse", "Left"));

        _injected.PressMouseButton(MouseButton.Left, x: 32, y: 16);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Select).IsHeld, Is.True);
            Assert.That(bindings.Action(Select).WasPressed, Is.True);
        });
    }

    [Test]
    public void Action_BoundToAGamepadButtonThatIsPressed_IsHeldAndWasPressed()
    {
        var bindings = Loaded(Binding("fire-on-south", Fire, "gamepad", "South"));
        var pad = PluggedIn();

        pad.PressButton(GamepadButton.South);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Fire).IsHeld, Is.True);
            Assert.That(bindings.Action(Fire).WasPressed, Is.True);
        });
    }

    [Test]
    public void Action_BoundToAGamepadAxisThatIsMoved_ReadsHowFarItIsPushed()
    {
        var bindings = Loaded(Binding("steer-on-left-x", Steer, "gamepad", "LeftX"));
        var pad = PluggedIn();

        pad.MoveAxis(GamepadAxis.LeftX, -1f);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Steer).Value, Is.EqualTo(-1f).Within(1f / 32767f));

            // A stick never makes an action held: how far it must move to count is the host's to decide.
            Assert.That(bindings.Action(Steer).IsHeld, Is.False);
        });
    }

    [Test]
    public void Action_NoLoadedBindingNamesIt_ReadsOffAndZero()
    {
        var bindings = Loaded(Binding("walk-on-w", Walk, "keyboard", "W"));

        _injected.PressKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        var unbound = bindings.Action(NothingBindsIt);
        Assert.Multiple(() =>
        {
            Assert.That(unbound.IsHeld, Is.False);
            Assert.That(unbound.WasPressed, Is.False);
            Assert.That(unbound.WasReleased, Is.False);
            Assert.That(unbound.Value, Is.Zero);
        });
    }

    [Test]
    public void Load_ADefOfEveryKind_NamesEveryActionTheyBindInIdOrder()
    {
        var bindings = Loaded(
            Binding("walk-on-w", Walk, "keyboard", "W"),
            Binding("select-on-click", Select, "mouse", "Left"),
            Binding("fire-on-south", Fire, "gamepad", "South"),
            Binding("steer-on-left-x", Steer, "gamepad", "LeftX"));

        var actions = Enumerable.Range(0, bindings.ActionCount).Select(bindings.ActionAt);

        Assert.That(actions, Is.EqualTo(TheActionsOfEveryKind));
    }

    [Test]
    public void TryKey_AnActionAKeyBinds_NamesThatKey()
    {
        var bindings = Loaded(
            Binding("walk-on-w", Walk, "keyboard", "W"),
            Binding("select-on-click", Select, "mouse", "Left"));

        var bound = bindings.TryKey(Walk, out var key);

        Assert.Multiple(() =>
        {
            Assert.That(bound, Is.True);
            Assert.That(key, Is.EqualTo(Key.W));
        });
    }

    [TestCaseSource(nameof(TheActionsNoKeyBinds))]
    public void TryKey_AnActionNoKeyBinds_SaysSoAndNamesNoKey(NamespacedId action)
    {
        var bindings = Loaded(
            Binding("select-on-click", Select, "mouse", "Left"),
            Binding("fire-on-south", Fire, "gamepad", "South"));

        var bound = bindings.TryKey(action, out var key);

        Assert.Multiple(() =>
        {
            Assert.That(bound, Is.False);
            Assert.That(key, Is.EqualTo(Key.Unknown));
        });
    }

    [Test]
    public void Action_BoundToAKeyPushedAndLetGoInsideOneFrame_WasPressedAndReleasedAndIsNotHeld()
    {
        var bindings = Loaded(Binding("walk-on-w", Walk, "keyboard", "W"));

        _injected.PressKey(Key.W);
        _injected.ReleaseKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Walk).WasPressed, Is.True);
            Assert.That(bindings.Action(Walk).WasReleased, Is.True);
            Assert.That(bindings.Action(Walk).IsHeld, Is.False);
        });
    }

    [Test]
    public void Action_BoundToAKeyThatCameUp_WasReleasedInThatFrameAlone()
    {
        var bindings = Loaded(Binding("walk-on-w", Walk, "keyboard", "W"));
        _injected.PressKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        _injected.ReleaseKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        var letGo = bindings.Action(Walk);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.Multiple(() =>
        {
            Assert.That(letGo.WasReleased, Is.True);
            Assert.That(letGo.IsHeld, Is.False);
            Assert.That(bindings.Action(Walk).WasReleased, Is.False, "the frame after it");
        });
    }

    [Test]
    public void Action_BoundToTwoKeysWithTheSecondGoingDown_WasNotPressedAgain()
    {
        var bindings = Loaded(
            Binding("walk-on-w", Walk, "keyboard", "W"),
            Binding("walk-on-up", Walk, "keyboard", "Up"));
        _injected.PressKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        _injected.PressKey(Key.Up);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Walk).WasPressed, Is.False, "it was already on");
            Assert.That(bindings.Action(Walk).IsHeld, Is.True);
        });

        _injected.ReleaseKey(Key.Up);
        _injected.PressKey(Key.Up);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        Assert.That(bindings.Action(Walk).WasPressed, Is.False, "W stayed down throughout");
    }

    [Test]
    public void Action_BoundToTwoKeysWithOneOfThemStillHeld_WasNotReleased()
    {
        var bindings = Loaded(
            Binding("walk-on-w", Walk, "keyboard", "W"),
            Binding("walk-on-up", Walk, "keyboard", "Up"));
        _injected.PressKey(Key.W);
        _injected.PressKey(Key.Up);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        _injected.ReleaseKey(Key.Up);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Walk).WasReleased, Is.False, "W is still down");
            Assert.That(bindings.Action(Walk).IsHeld, Is.True);
        });
    }

    [Test]
    public void GamepadButtonsAndAxes_ShareNoName_SoOneFieldOfADefNamesEither()
    {
        var buttons = Enum.GetNames<GamepadButton>();
        var axes = Enum.GetNames<GamepadAxis>();

        Assert.That(
            buttons.Intersect(axes, StringComparer.Ordinal).Where(name => !string.Equals(name, nameof(GamepadAxis.Unknown), StringComparison.Ordinal)),
            Is.Empty);
    }

    [Test]
    public void Action_BoundToTheWheelTurnedAwayFromThePlayer_WasPressedAndCarriesTheNotches()
    {
        var bindings = Loaded(Binding("zoom-on-the-wheel", Zoom, "mouse", "WheelUp"));

        _injected.ScrollWheel(0, 2);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Zoom).WasPressed, Is.True);
            Assert.That(bindings.Action(Zoom).Value, Is.EqualTo(2));
            Assert.That(bindings.Action(Zoom).IsHeld, Is.False, "a notch is an impulse, never held");
        });
    }

    [Test]
    public void Action_BoundToTheWheelTurnedTheOtherWay_IsNotPressed()
    {
        var bindings = Loaded(Binding("zoom-on-the-wheel", Zoom, "mouse", "WheelUp"));

        _injected.ScrollWheel(0, -2);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.That(bindings.Action(Zoom).WasPressed, Is.False);
    }

    [Test]
    public void Action_BoundToTheWheelInTheFrameAfterItTurned_IsPressedNoLonger()
    {
        var bindings = Loaded(Binding("zoom-on-the-wheel", Zoom, "mouse", "WheelDown"));

        _injected.ScrollWheel(0, -1);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        Assert.That(bindings.Action(Zoom).WasPressed, Is.True, "the frame the wheel turned in");

        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.That(bindings.Action(Zoom).WasPressed, Is.False);
    }

    /// <summary>
    /// What the interface took of the frame reads as though nothing touched it: the mouse button and the
    /// wheel give nothing while the pointer is the interface's, and the keyboard is untouched, so an action
    /// on both a key and the mouse still answers to its key.
    /// </summary>
    [Test]
    public void Resolve_WithThePointerTaken_LeavesTheMouseAndTheWheelOffAndTheKeyboardAlone()
    {
        var bindings = Loaded(
            Binding("select-on-the-left-button", Select, "mouse", "Left"),
            Binding("zoom-on-the-wheel", Zoom, "mouse", "WheelUp"),
            Binding("fire-on-the-right-button", Fire, "mouse", "Right"),
            Binding("fire-on-space", Fire, "keyboard", "Space"));

        _injected.PressMouseButton(MouseButton.Left, 4, 4);
        _injected.PressMouseButton(MouseButton.Right, 4, 4);
        _injected.ScrollWheel(0, 1);
        _injected.PressKey(Key.Space);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input, new TakenInput { PointerIsTaken = true });

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Select).WasPressed, Is.False, "the button the interface took");
            Assert.That(bindings.Action(Select).IsHeld, Is.False);
            Assert.That(bindings.Action(Zoom).WasPressed, Is.False, "the wheel the interface took");
            Assert.That(bindings.Action(Fire).WasPressed, Is.True, "the key of an action the mouse also binds");
            Assert.That(bindings.Action(Fire).IsHeld, Is.True);
        });
    }

    /// <summary>
    /// While a field of the interface holds the keyboard every key is the interface's: no action a pack put
    /// on a key is submitted, and the pointer is untouched, so a mouse binding still acts while the player
    /// types.
    /// </summary>
    [Test]
    public void Resolve_WithTheWholeKeyboardTaken_SubmitsNoActionOnAKeyAndLeavesTheMouseAlone()
    {
        var bindings = Loaded(
            Binding("walk-on-w", Walk, "keyboard", "W"),
            Binding("select-on-the-left-button", Select, "mouse", "Left"));

        _injected.PressKey(Key.W);
        _injected.PressMouseButton(MouseButton.Left, 4, 4);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input, new TakenInput { KeysTaken = EveryKey() });

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Walk).WasPressed, Is.False, "the key the interface took");
            Assert.That(bindings.Action(Walk).IsHeld, Is.False);
            Assert.That(bindings.Action(Select).WasPressed, Is.True, "the pointer is not taken");
        });
    }

    /// <summary>
    /// While a widget the keyboard only navigates holds the focus, the interface takes the keys navigation
    /// itself used and no others: every other key still reaches the game.
    /// </summary>
    [Test]
    public void Resolve_WithOneKeyTaken_SubmitsEveryOtherKeysActionAsBefore()
    {
        var bindings = Loaded(
            Binding("walk-on-w", Walk, "keyboard", "W"),
            Binding("fire-on-space", Fire, "keyboard", "Space"));

        _injected.PressKey(Key.W);
        _injected.PressKey(Key.Space);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input, new TakenInput { KeysTaken = TheKeys(Key.W) });

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Walk).WasPressed, Is.False, "the key the interface took");
            Assert.That(bindings.Action(Fire).WasPressed, Is.True, "the key it did not");
        });
    }

    /// <summary>
    /// A key held since before the interface took the keyboard stays with the game until it is released
    /// (goal.md of work/m5-keyboard-text-entry, *Approach*, "Claiming"): a player walking with a key held
    /// who clicks into a field keeps walking, and stops when the key comes up rather than the moment the
    /// field takes the keyboard.
    /// </summary>
    [Test]
    public void Resolve_AKeyHeldSinceBeforeTheKeyboardWasTaken_KeepsActingUntilItIsReleased()
    {
        var bindings = Loaded(Binding("walk-on-w", Walk, "keyboard", "W"));

        _injected.PressKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        Assert.That(bindings.Action(Walk).IsHeld, Is.True, "the game had the key before the interface");

        _pump.NextFrame();
        bindings.Resolve(_pump.Input, new TakenInput { KeysTaken = EveryKey() });
        Assert.That(bindings.Action(Walk).IsHeld, Is.True, "still held through the claim");

        _injected.ReleaseKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input, new TakenInput { KeysTaken = EveryKey() });

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Walk).WasReleased, Is.True, "the game sees it let go");
            Assert.That(bindings.Action(Walk).IsHeld, Is.False);
        });
    }

    /// <summary>
    /// The key the game kept is that one press and no more: pressed again while the interface still holds
    /// the keyboard, it is the interface's like every other key.
    /// </summary>
    [Test]
    public void Resolve_AKeyTheGameKeptPressedAgainWhileTheKeyboardIsStillTaken_SubmitsNothing()
    {
        var bindings = Loaded(Binding("walk-on-w", Walk, "keyboard", "W"));

        _injected.PressKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        _injected.ReleaseKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input, new TakenInput { KeysTaken = EveryKey() });

        _injected.PressKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input, new TakenInput { KeysTaken = EveryKey() });

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Walk).WasPressed, Is.False);
            Assert.That(bindings.Action(Walk).IsHeld, Is.False);
        });
    }

    /// <summary>
    /// A key pressed while the interface holds the keyboard and still held once it gives the keyboard back
    /// is the game's again: nothing is held back any longer than the claim itself.
    /// </summary>
    [Test]
    public void Resolve_AKeyHeldThroughTheClaimAndAfterIt_SubmitsItsActionOnceTheClaimIsOver()
    {
        var bindings = Loaded(Binding("walk-on-w", Walk, "keyboard", "W"));

        _injected.PressKey(Key.W);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input, new TakenInput { KeysTaken = EveryKey() });
        Assert.That(bindings.Action(Walk).IsHeld, Is.False, "the key was pressed while typing");

        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.That(bindings.Action(Walk).IsHeld, Is.True);
    }

    [Test]
    public void MouseButtonsAndTheWheel_ShareNoName_SoOneFieldOfADefNamesEither()
    {
        var buttons = Enum.GetNames<MouseButton>();
        var turns = Enum.GetNames<MouseWheel>();

        Assert.That(
            buttons.Intersect(turns, StringComparer.Ordinal).Where(name => !string.Equals(name, nameof(MouseWheel.Unknown), StringComparison.Ordinal)),
            Is.Empty);
    }

    /// <summary>The whole keyboard, which is what the interface takes while a field is being typed in.</summary>
    private static KeySet EveryKey()
    {
        var keys = new KeySet();
        keys.AddEveryKey();
        return keys;
    }

    /// <summary>The keys the interface used this frame and no others.</summary>
    private static KeySet TheKeys(params Key[] keys)
    {
        var taken = new KeySet();
        foreach (var key in keys)
        {
            taken.Add(key);
        }

        return taken;
    }

    /// <summary>One binding def as a pack writes it.</summary>
    private static string Binding(string name, NamespacedId action, string device, string input) =>
        $$"""
          {
            "type": "{{InputBindings.DefType}}",
            "id": "{{BindingPack.Id}}:{{name}}",
            "action": "{{action}}",
            "device": "{{device}}",
            "input": "{{input}}"
          }
          """;

    private static InputBindings Loaded(params string[] defs)
    {
        using var pack = BindingPack.Holding($"[{string.Join(',', defs)}]");
        var bindings = new InputBindings();
        var load = pack.LoadInto(bindings);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return bindings;
    }

    // A pad the engine opens on the next frame, which is the frame its name is read in. The fixture's own
    // teardown leaves nothing plugged in for the next test, as the devices go when the App does.
    private InjectedDevice PluggedIn()
    {
        var pad = new InjectedDevice(_app, PadName);
        _pump.NextFrame();
        return pad;
    }
}
