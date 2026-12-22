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
