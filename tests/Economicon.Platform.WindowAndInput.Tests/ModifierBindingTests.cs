// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Platform.WindowAndInput.Tests;

/// <summary>
/// A binding may name the modifiers that must be down with it (goal.md, *Approach*, "Modifiers"): left and
/// right count the same, the binding naming the most of them wins the key it is on, and a binding naming
/// none fires whatever else is held, as a binding without the field always did.
/// </summary>
// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another.
[NonParallelizable]
public class ModifierBindingTests
{
    private const string Title = "Economicon modifier binding test";
    private const int Width = 320;
    private const int Height = 180;

    // The key every binding below is on, and the one the pair of tests on two keys uses beside it.
    private const Key TheKey = Key.W;

    private static readonly NamespacedId Walk = new($"{BindingPack.Id}:walk");
    private static readonly NamespacedId Sprint = new($"{BindingPack.Id}:sprint");
    private static readonly NamespacedId Creep = new($"{BindingPack.Id}:creep");

    /// <summary>
    /// The modifier key a machine's own shortcuts are on: the Command key on macOS, the Control key
    /// everywhere else. A binding naming the shortcut modifier answers to this one.
    /// </summary>
    private static Key TheShortcutKey => OperatingSystem.IsMacOS() ? Key.LeftGui : Key.LeftControl;

    /// <summary>
    /// The modifier key the other systems put their shortcuts on, which this machine's shortcut modifier
    /// must not answer to.
    /// </summary>
    private static Key TheOtherSystemsShortcutKey => OperatingSystem.IsMacOS() ? Key.LeftControl : Key.LeftGui;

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

    // Every test starts from a frame with nothing waiting and nothing left down by another test.
    [SetUp]
    public void LetGoOfEveryKeyAndDrainWhateverIsWaiting()
    {
        foreach (var key in Enum.GetValues<Key>())
        {
            if (_pump.Input.IsKeyHeld(key))
            {
                _injected.ReleaseKey(key);
            }
        }

        _pump.NextFrame();
        _pump.NextFrame();
    }

    [Test]
    public void Action_ABindingNamingShiftWhileAShiftKeyIsHeld_IsOn()
    {
        var bindings = Loaded(Def("walk-shifted", Walk, TheKey, "shift"));

        Press(Key.LeftShift, TheKey);
        var walk = Resolved(bindings, Walk);

        Assert.Multiple(() =>
        {
            Assert.That(walk.IsHeld, Is.True);
            Assert.That(walk.WasPressed, Is.True, "in the first frame after the key went down");
        });
    }

    [Test]
    public void Action_ABindingNamingShiftWithNoShiftKeyHeld_IsOff()
    {
        var bindings = Loaded(Def("walk-shifted", Walk, TheKey, "shift"));

        Press(TheKey);
        var walk = Resolved(bindings, Walk);

        Assert.Multiple(() =>
        {
            Assert.That(walk.IsHeld, Is.False);
            Assert.That(walk.WasPressed, Is.False);

            // The key really was down, so the action is off because the modifier was not.
            Assert.That(_pump.Input.IsKeyHeld(TheKey), Is.True);
        });
    }

    [Test]
    public void Action_ABindingNamingShiftWhileTheRightShiftKeyIsHeld_IsOnAsItIsWithTheLeft()
    {
        var bindings = Loaded(Def("walk-shifted", Walk, TheKey, "shift"));

        Press(Key.RightShift, TheKey);

        Assert.That(Resolved(bindings, Walk).IsHeld, Is.True);
    }

    /// <summary>
    /// The rule Shift+Tab needs: the binding naming more modifiers takes the key, so the bare binding on it
    /// does not also fire. Without it a player holding Shift would move the focus both ways at once.
    /// </summary>
    [Test]
    public void Action_TwoBindingsOnOneKeyWhereOneNamesShift_LeavesOnlyTheOneNamingShiftOnWhileShiftIsHeld()
    {
        var bindings = Loaded(Def("walk-plain", Walk, TheKey), Def("sprint-shifted", Sprint, TheKey, "shift"));

        Press(Key.LeftShift, TheKey);

        Assert.Multiple(() =>
        {
            Assert.That(Resolved(bindings, Sprint).IsHeld, Is.True, "the binding naming the modifier that is held");
            Assert.That(bindings.Action(Walk).IsHeld, Is.False, "the bare binding on the same key");
            Assert.That(bindings.Action(Walk).WasPressed, Is.False);
        });
    }

    [Test]
    public void Action_TwoBindingsOnOneKeyWhereOneNamesShift_LeavesTheBareOneOnWhileNoShiftIsHeld()
    {
        var bindings = Loaded(Def("walk-plain", Walk, TheKey), Def("sprint-shifted", Sprint, TheKey, "shift"));

        Press(TheKey);

        Assert.Multiple(() =>
        {
            Assert.That(Resolved(bindings, Walk).IsHeld, Is.True);
            Assert.That(bindings.Action(Sprint).IsHeld, Is.False);
        });
    }

    /// <summary>
    /// Three bindings deep: the longest match held wins the key, and both shorter ones stay off, so a
    /// binding is never shadowed by one that names fewer modifiers than it.
    /// </summary>
    [Test]
    public void Action_ThreeBindingsOnOneKeyWithTwoModifiersHeld_LeavesOnlyTheOneNamingBothOn()
    {
        var bindings = Loaded(
            Def("walk-plain", Walk, TheKey),
            Def("sprint-shifted", Sprint, TheKey, "shift"),
            Def("creep-shifted-and-alted", Creep, TheKey, "shift", "alt"));

        Press(Key.LeftShift, Key.LeftAlt, TheKey);

        Assert.Multiple(() =>
        {
            Assert.That(Resolved(bindings, Creep).IsHeld, Is.True);
            Assert.That(bindings.Action(Sprint).IsHeld, Is.False);
            Assert.That(bindings.Action(Walk).IsHeld, Is.False);
        });
    }

    [Test]
    public void Action_ABindingNamingTwoModifiersWithOnlyOneOfThemHeld_IsOff()
    {
        var bindings = Loaded(Def("creep-shifted-and-alted", Creep, TheKey, "shift", "alt"));

        Press(Key.LeftShift, TheKey);

        Assert.That(Resolved(bindings, Creep).IsHeld, Is.False);
    }

    /// <summary>
    /// What every binding file written before the field existed must keep doing: a binding with no
    /// modifiers of its own fires whatever else is held.
    /// </summary>
    [Test]
    public void Action_ABindingWithNoModifierFieldWhileShiftIsHeld_IsOnAsItIsWithNothingHeld()
    {
        var bindings = Loaded(Def("walk-plain", Walk, TheKey));

        Press(Key.LeftShift, TheKey);

        Assert.That(Resolved(bindings, Walk).IsHeld, Is.True);
    }

    [Test]
    public void Action_ABindingNamingAnEmptyListOfModifiers_IsOnWhateverElseIsHeld()
    {
        var bindings = Loaded(Def("walk-plain", Walk, TheKey, []));

        Press(Key.LeftShift, TheKey);

        Assert.That(Resolved(bindings, Walk).IsHeld, Is.True);
    }

    [Test]
    public void Action_ABindingNamingTheShortcutModifierWhileThisMachinesShortcutKeyIsHeld_IsOn()
    {
        var bindings = Loaded(Def("walk-shortcut", Walk, TheKey, "shortcut"));

        Press(TheShortcutKey, TheKey);

        Assert.That(Resolved(bindings, Walk).IsHeld, Is.True);
    }

    [Test]
    public void Action_ABindingNamingTheShortcutModifierWhileTheOtherSystemsShortcutKeyIsHeld_IsOff()
    {
        var bindings = Loaded(Def("walk-shortcut", Walk, TheKey, "shortcut"));

        Press(TheOtherSystemsShortcutKey, TheKey);

        Assert.That(Resolved(bindings, Walk).IsHeld, Is.False);
    }

    /// <summary>
    /// A key the Control modifier is bound over is still a key: holding it alone fires the binding that is
    /// on that key itself, which is how a modifier key stays bindable.
    /// </summary>
    [Test]
    public void Action_ABindingOnAModifierKeyItself_IsOnWhileThatKeyIsHeld()
    {
        var bindings = Loaded(Def("sprint-on-shift", Sprint, Key.LeftShift));

        Press(Key.LeftShift);

        Assert.That(Resolved(bindings, Sprint).IsHeld, Is.True);
    }

    /// <summary>
    /// Modifiers are keyboard state whatever device the binding is on, so a mouse button carries them too.
    /// </summary>
    [Test]
    public void Action_AMouseBindingNamingShift_IsOnOnlyWhileAShiftKeyIsHeld()
    {
        var bindings = Loaded(MouseDef("walk-shift-clicked", Walk, "shift"));

        _injected.PressMouseButton(MouseButton.Left, x: 32, y: 16);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        var withNoShift = bindings.Action(Walk);

        _injected.PressKey(Key.LeftShift);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        var withShift = bindings.Action(Walk);

        Assert.Multiple(() =>
        {
            Assert.That(withNoShift.IsHeld, Is.False);
            Assert.That(withShift.IsHeld, Is.True);
        });
    }

    /// <summary>
    /// Letting the modifier go leaves the action off in that very frame, rather than keeping it on until the
    /// key it is bound to comes up too.
    /// </summary>
    [Test]
    public void Action_TheModifierReleasedWhileTheKeyIsStillHeld_IsOffFromThatFrameOn()
    {
        var bindings = Loaded(Def("walk-shifted", Walk, TheKey, "shift"));

        Press(Key.LeftShift, TheKey);
        Assert.That(Resolved(bindings, Walk).IsHeld, Is.True, "while both are down");

        _injected.ReleaseKey(Key.LeftShift);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.Multiple(() =>
        {
            Assert.That(bindings.Action(Walk).IsHeld, Is.False);

            // The key it is bound to is still down, so the frame holds it and only the modifier went away.
            Assert.That(_pump.Input.IsKeyHeld(TheKey), Is.True);
        });
    }

    /// <summary>
    /// Pressing the modifier after the key has the action on from that frame, so a player who holds the key
    /// first and reaches for Shift second still gets what Shift+key is bound to.
    /// </summary>
    [Test]
    public void Action_TheModifierPressedAfterTheKeyIsAlreadyDown_IsOnFromThatFrameOn()
    {
        var bindings = Loaded(Def("walk-shifted", Walk, TheKey, "shift"));

        Press(TheKey);
        Assert.That(Resolved(bindings, Walk).IsHeld, Is.False, "the key alone");

        _injected.PressKey(Key.LeftShift);
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);

        Assert.That(bindings.Action(Walk).IsHeld, Is.True);
    }

    /// <summary>
    /// A frame's ordered key events are what a repeat arrives in, and an action's state over a whole frame
    /// cannot tell one repeat of a held key from the next, so whatever replays those events asks which action
    /// each key fires. The modifiers decide it the same way resolving a frame does.
    /// </summary>
    [Test]
    public void TryAction_AKeyTwoBindingsAreOnWhileTheModifierOfOneIsHeld_NamesTheActionNamingThatModifier()
    {
        var bindings = Loaded(Def("walk-plain", Walk, TheKey), Def("sprint-shifted", Sprint, TheKey, "shift"));

        Press(Key.LeftShift, TheKey);
        _pump.NextFrame();
        var named = bindings.TryAction(TheKey, _pump.Input, out var action);

        Assert.Multiple(() =>
        {
            Assert.That(named, Is.True);
            Assert.That(action, Is.EqualTo(Sprint));
        });
    }

    [Test]
    public void TryAction_AKeyTwoBindingsAreOnWithNoModifierHeld_NamesTheActionNamingNone()
    {
        var bindings = Loaded(Def("walk-plain", Walk, TheKey), Def("sprint-shifted", Sprint, TheKey, "shift"));

        Press(TheKey);
        _pump.NextFrame();
        var named = bindings.TryAction(TheKey, _pump.Input, out var action);

        Assert.Multiple(() =>
        {
            Assert.That(named, Is.True);
            Assert.That(action, Is.EqualTo(Walk));
        });
    }

    [Test]
    public void TryAction_AKeyWhoseOnlyBindingNamesAModifierThatIsNotHeld_NamesNoAction()
    {
        var bindings = Loaded(Def("walk-shifted", Walk, TheKey, "shift"));

        Press(TheKey);
        _pump.NextFrame();
        var named = bindings.TryAction(TheKey, _pump.Input, out var action);

        Assert.Multiple(() =>
        {
            Assert.That(named, Is.False);
            Assert.That(action, Is.EqualTo(default(NamespacedId)));
        });
    }

    [Test]
    public void TryAction_AKeyNoBindingIsOn_NamesNoAction()
    {
        var bindings = Loaded(Def("walk-plain", Walk, TheKey));

        var named = bindings.TryAction(Key.Q, _pump.Input, out _);

        Assert.That(named, Is.False);
    }

    /// <summary>
    /// The key need not be down: a replay asks about an event that already happened, and by the time it does
    /// the frame may have let the key go again. Only the modifiers are read off the frame.
    /// </summary>
    [Test]
    public void TryAction_AKeyThatIsNotHeldAtAll_StillNamesTheActionItIsBoundTo()
    {
        var bindings = Loaded(Def("walk-plain", Walk, TheKey));

        var named = bindings.TryAction(TheKey, _pump.Input, out var action);

        Assert.Multiple(() =>
        {
            Assert.That(named, Is.True);
            Assert.That(action, Is.EqualTo(Walk));
            Assert.That(_pump.Input.IsKeyHeld(TheKey), Is.False);
        });
    }

    private static string Def(string name, NamespacedId action, Key key, params string[] modifiers) =>
        OneDef(name, action, "keyboard", key.ToString(), modifiers);

    private static string MouseDef(string name, NamespacedId action, params string[] modifiers) =>
        OneDef(name, action, "mouse", "Left", modifiers);

    // A def with no modifier field at all when the test named none, so the field's absence is what loads.
    private static string OneDef(string name, NamespacedId action, string device, string input, string[] modifiers) =>
        $$"""
          {
            "type": "{{InputBindings.DefType}}",
            "id": "{{BindingPack.Id}}:{{name}}",
            "action": "{{action}}",
            "device": "{{device}}",
            "input": "{{input}}"{{Field(modifiers)}}
          }
          """;

    private static string Field(string[] modifiers) =>
        modifiers.Length == 0 ? "" : $",\n  \"modifiers\": [{string.Join(", ", modifiers.Select(name => $"\"{name}\""))}]";

    private static InputBindings Loaded(params string[] defs)
    {
        using var pack = BindingPack.Holding($"[{string.Join(',', defs)}]");
        var bindings = new InputBindings();
        var load = pack.LoadInto(bindings);
        Assert.That(load.Errors, Is.Empty, string.Join("; ", load.Errors.Select(fault => fault.ToString())));
        return bindings;
    }

    private void Press(params Key[] keys)
    {
        foreach (var key in keys)
        {
            _injected.PressKey(key);
        }
    }

    private ActionState Resolved(InputBindings bindings, NamespacedId action)
    {
        _pump.NextFrame();
        bindings.Resolve(_pump.Input);
        return bindings.Action(action);
    }
}
